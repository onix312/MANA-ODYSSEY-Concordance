using System;
using System.Collections.Generic;
using System.Linq;
using ManaOdyssey;
using ManaOdyssey.Core;
using ManaOdyssey.Council;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    // =========================================================================
    // GameComponent tracking Abyssal Debt & Active Lifelinks
    // =========================================================================

    public class GameComponent_Concordance : GameComponent
    {
        public class LifelinkEntry : IExposable
        {
            public Pawn protectedPawn;
            public Pawn anchorPawn;
            public float fraction;
            public int expireTick;

            public void ExposeData()
            {
                Scribe_References.Look(ref protectedPawn, "protectedPawn");
                Scribe_References.Look(ref anchorPawn, "anchorPawn");
                Scribe_Values.Look(ref fraction, "fraction", 0.45f);
                Scribe_Values.Look(ref expireTick, "expireTick", 0);
            }
        }

        public class DebtEntry : IExposable
        {
            public Pawn pawn;
            public int nextDueTick;

            public void ExposeData()
            {
                Scribe_References.Look(ref pawn, "pawn");
                Scribe_Values.Look(ref nextDueTick, "nextDueTick", 0);
            }
        }

        private List<LifelinkEntry> links = new List<LifelinkEntry>();
        private List<DebtEntry> debts = new List<DebtEntry>();
        private List<OathEntry> oaths = new List<OathEntry>();
        private List<TetherEntry> tethers = new List<TetherEntry>();
        private List<DreamDebtEntry> dreamDebts = new List<DreamDebtEntry>();
        private List<ShieldEntry> convoyShields = new List<ShieldEntry>();
        private Dictionary<int, float> wordRep = new Dictionary<int, float>();
        private Dictionary<int, IntVec3> traumaCells = new Dictionary<int, IntVec3>();
        private int lastCheckTick;
        private int lastFastTick;

        public class OathEntry : IExposable
        {
            public Pawn pawn;
            public Pawn caster;
            public string kind; // HoldGround | StayByCaster | WorkOrder | ManaLoan
            public IntVec3 anchor;
            public float radius;
            public string jobDefName;
            public float loanAmount;
            public int expireTick;

            public void ExposeData()
            {
                Scribe_References.Look(ref pawn, "pawn");
                Scribe_References.Look(ref caster, "caster");
                Scribe_Values.Look(ref kind, "kind", "HoldGround");
                Scribe_Values.Look(ref anchor, "anchor");
                Scribe_Values.Look(ref radius, "radius", 3f);
                Scribe_Values.Look(ref jobDefName, "jobDefName", "");
                Scribe_Values.Look(ref loanAmount, "loanAmount", 0f);
                Scribe_Values.Look(ref expireTick, "expireTick", 0);
            }
        }

        public class TetherEntry : IExposable
        {
            public Pawn pawn;
            public IntVec3 anchor;
            public float leashRadius;
            public int expireTick;

            public void ExposeData()
            {
                Scribe_References.Look(ref pawn, "pawn");
                Scribe_Values.Look(ref anchor, "anchor");
                Scribe_Values.Look(ref leashRadius, "leashRadius", 3.5f);
                Scribe_Values.Look(ref expireTick, "expireTick", 0);
            }
        }

        public class DreamDebtEntry : IExposable
        {
            public Pawn pawn;
            public float amount;
            public int dueTick;

            public void ExposeData()
            {
                Scribe_References.Look(ref pawn, "pawn");
                Scribe_Values.Look(ref amount, "amount", 0f);
                Scribe_Values.Look(ref dueTick, "dueTick", 0);
            }
        }

        public class ShieldEntry : IExposable
        {
            public Pawn pawn;
            public float angle;

            public void ExposeData()
            {
                Scribe_References.Look(ref pawn, "pawn");
                Scribe_Values.Look(ref angle, "angle", 0f);
            }
        }

        public GameComponent_Concordance(Game game) { }

        public static GameComponent_Concordance Self => Current.Game?.GetComponent<GameComponent_Concordance>();

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref links, "moc_links", LookMode.Deep);
            Scribe_Collections.Look(ref debts, "moc_debts", LookMode.Deep);
            Scribe_Collections.Look(ref oaths, "moc_oaths", LookMode.Deep);
            Scribe_Collections.Look(ref tethers, "moc_tethers", LookMode.Deep);
            Scribe_Collections.Look(ref dreamDebts, "moc_dreamDebts", LookMode.Deep);
            Scribe_Collections.Look(ref convoyShields, "moc_convoyShields", LookMode.Deep);
            Scribe_Collections.Look(ref wordRep, "moc_wordRep", LookMode.Value, LookMode.Value);
            Scribe_Values.Look(ref lastCheckTick, "moc_lastCheck", 0);
            if (links == null) links = new List<LifelinkEntry>();
            if (debts == null) debts = new List<DebtEntry>();
            if (oaths == null) oaths = new List<OathEntry>();
            if (tethers == null) tethers = new List<TetherEntry>();
            if (dreamDebts == null) dreamDebts = new List<DreamDebtEntry>();
            if (convoyShields == null) convoyShields = new List<ShieldEntry>();
            if (wordRep == null) wordRep = new Dictionary<int, float>();
            if (traumaCells == null) traumaCells = new Dictionary<int, IntVec3>();
        }

        public float GetWordRep(Faction f) => f != null && wordRep.TryGetValue(f.loadID, out float v) ? v : 0f;

        public void AdjustWordRep(Faction f, float delta)
        {
            if (f == null) return;
            wordRep[f.loadID] = Mathf.Clamp(GetWordRep(f) + delta, -30f, 35f);
        }

        public void RecordTraumaCell(Pawn p, IntVec3 cell)
        {
            if (p != null) traumaCells[p.thingIDNumber] = cell;
        }

        public IntVec3? GetLastTraumaCell(Pawn p)
        {
            if (p != null && traumaCells.TryGetValue(p.thingIDNumber, out IntVec3 c)) return c;
            return null;
        }

        public void RegisterTether(Pawn p, IntVec3 anchor, float r, int expireTick)
        {
            if (p == null) return;
            tethers.RemoveAll(t => t.pawn == null || t.pawn == p);
            tethers.Add(new TetherEntry { pawn = p, anchor = anchor, leashRadius = r, expireTick = expireTick });
        }

        public void RegisterConvoyShield(Pawn p, float angle)
        {
            if (p == null) return;
            convoyShields.RemoveAll(s => s.pawn == null || s.pawn == p);
            convoyShields.Add(new ShieldEntry { pawn = p, angle = angle });
        }

        public bool TryAbsorbConvoyShield(Pawn victim, DamageInfo dinfo)
        {
            if (victim?.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_ConvoyShield) != true) return false;
            ShieldEntry entry = convoyShields.FirstOrDefault(s => s.pawn == victim);
            if (entry == null || dinfo.Weapon == null || !dinfo.Weapon.IsRangedWeapon) return false;
            float diff = Mathf.Abs(Mathf.DeltaAngle(entry.angle, dinfo.Angle));
            if (diff > 105f) return false;
            convoyShields.Remove(entry);
            Hediff h = victim.health.hediffSet.GetFirstHediffOfDef(ConcordanceDefOf.MOC_ConvoyShield);
            if (h != null) victim.health.RemoveHediff(h);
            FleckMaker.ThrowLightningGlow(victim.DrawPos, victim.Map, 1.3f);
            return true;
        }

        public bool HasActiveHoldOath(Pawn victim) => oaths.Any(o => o.pawn == victim && (o.kind == "HoldGround" || o.kind == "StayByCaster"));

        public void RegisterDreamDebt(Pawn p, float amount, int dueTick)
        {
            if (p == null || amount <= 0.01f) return;
            dreamDebts.Add(new DreamDebtEntry { pawn = p, amount = amount, dueTick = dueTick });
        }

        public void RegisterOath(Pawn p, Pawn caster, string kind, IntVec3 anchor, float radius, string jobDefName, float loanAmount, int expireTick)
        {
            if (p == null) return;
            oaths.RemoveAll(o => o.pawn == null || o.pawn == p);
            oaths.Add(new OathEntry
            {
                pawn = p, caster = caster, kind = kind, anchor = anchor, radius = radius,
                jobDefName = jobDefName, loanAmount = loanAmount, expireTick = expireTick
            });
        }

        public void TrimOldContourNodes(Pawn owner, int maxNodes)
        {
            ThingDef nd = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ContourNode");
            if (nd == null || owner?.Map == null) return;
            var mine = owner.Map.listerThings.ThingsOfDef(nd)
                .Where(t => t.TryGetComp<CompRuneContourNode>()?.owner == owner)
                .OrderBy(t => t.TryGetComp<CompRuneContourNode>()?.expireTick ?? 0)
                .ToList();
            while (mine.Count > maxNodes)
            {
                mine[0].Destroy();
                mine.RemoveAt(0);
            }
        }

        public void RegisterLifelink(Pawn protectedPawn, Pawn anchorPawn, float fraction, int expireTick)
        {
            if (protectedPawn == null || anchorPawn == null) return;
            links.RemoveAll(l => l.protectedPawn == null || l.protectedPawn == protectedPawn);
            links.Add(new LifelinkEntry
            {
                protectedPawn = protectedPawn,
                anchorPawn = anchorPawn,
                fraction = Mathf.Clamp(fraction, 0.1f, 0.8f),
                expireTick = expireTick
            });
        }

        public bool TryRedirectLifelink(Pawn victim, DamageInfo dinfo, out float reducedAmount)
        {
            reducedAmount = dinfo.Amount;
            int now = Find.TickManager?.TicksGame ?? 0;
            links.RemoveAll(l => l.protectedPawn == null || l.anchorPawn == null || l.protectedPawn.Dead || l.anchorPawn.Dead || l.expireTick <= now);
            LifelinkEntry entry = links.FirstOrDefault(l => l.protectedPawn == victim);
            if (entry == null || entry.anchorPawn.Map != victim.Map) return false;

            float shared = dinfo.Amount * entry.fraction;
            reducedAmount = dinfo.Amount - shared;
            if (shared > 1f)
            {
                // Anchor pays gently via mana first if possible, otherwise takes blunt/non-lethal feedback
                CompManaCast mana = entry.anchorPawn.TryGetComp<CompManaCast>();
                if (mana != null && mana.TrySpend(shared * 1.6f)) return true;
                DamageInfo echo = new DamageInfo(DamageDefOf.Stun, Mathf.Min(10f, shared * 0.6f), 0f, -1f, dinfo.Instigator);
                entry.anchorPawn.TakeDamage(echo);
            }
            return true;
        }

        public void RegisterAbyssalDebt(Pawn pawn)
        {
            if (pawn == null) return;
            debts.RemoveAll(d => d.pawn == null || d.pawn == pawn);
            int interval = Mathf.RoundToInt(ConcordanceMod.Settings.abyssalDebtDays * 60000f);
            debts.Add(new DebtEntry
            {
                pawn = pawn,
                nextDueTick = (Find.TickManager?.TicksGame ?? 0) + interval
            });
        }

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;

            // Fast check every 60 ticks (1s): active oaths, tethers, dream debts, antidote depots, surrender offers
            if (now - lastFastTick >= 60)
            {
                lastFastTick = now;
                TickFastSystems(now);
            }

            if (now - lastCheckTick < 2500) return; // check abyssal debts once per game hour
            lastCheckTick = now;

            links.RemoveAll(l => l.protectedPawn == null || l.anchorPawn == null || l.protectedPawn.Dead || l.anchorPawn.Dead || l.expireTick <= now);
            debts.RemoveAll(d => d.pawn == null || d.pawn.Dead);

            for (int i = debts.Count - 1; i >= 0; i--)
            {
                DebtEntry d = debts[i];
                if (d.pawn.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_AbyssalDebt) != true)
                {
                    debts.RemoveAt(i);
                    continue;
                }
                if (now >= d.nextDueTick)
                {
                    int interval = Mathf.RoundToInt(ConcordanceMod.Settings.abyssalDebtDays * 60000f);
                    d.nextDueTick = now + interval;

                    CompManaCast mana = d.pawn.TryGetComp<CompManaCast>();
                    if (mana != null && mana.TrySpend(mana.MaxMana * 0.55f))
                    {
                        Messages.Message("MOC_Msg_DebtPaid".Translate(d.pawn.LabelShortCap.Named("PAWN")),
                            d.pawn, MessageTypeDefOf.NeutralEvent);
                    }
                    else
                    {
                        if (ConcordanceDefOf.MOC_Thought_AbyssalDread != null)
                            d.pawn.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_AbyssalDread);
                        AwakeningAndControlUtil.ApplySedation(d.pawn, 0.35f);
                        Messages.Message("MOC_Msg_DebtUnpaid".Translate(d.pawn.LabelShortCap.Named("PAWN")),
                            d.pawn, MessageTypeDefOf.NegativeEvent);
                    }
                }
            }
        }

        private void TickFastSystems(int now)
        {
            // 1. Check active tethers (pull back if exceeding leash radius)
            for (int i = tethers.Count - 1; i >= 0; i--)
            {
                TetherEntry t = tethers[i];
                if (t.pawn == null || t.pawn.Dead || !t.pawn.Spawned || now >= t.expireTick)
                {
                    tethers.RemoveAt(i);
                    continue;
                }
                if (t.pawn.Position.DistanceTo(t.anchor) > t.leashRadius)
                {
                    IntVec3 back = CellFinder.RandomClosewalkCellNear(t.anchor, t.pawn.Map, 1);
                    if (back.IsValid)
                    {
                        t.pawn.Position = back;
                        t.pawn.Notify_Teleported(false, true);
                        t.pawn.stances?.stunner?.StunFor(30, null, addBattleLog: false);
                    }
                }
            }

            // 2. Check active conditional oaths
            for (int i = oaths.Count - 1; i >= 0; i--)
            {
                OathEntry o = oaths[i];
                if (o.pawn == null || o.pawn.Dead || !o.pawn.Spawned)
                {
                    oaths.RemoveAt(i);
                    continue;
                }
                bool broken = false;
                if (o.kind == "HoldGround" && o.pawn.Position.DistanceTo(o.anchor) > o.radius) broken = true;
                if (o.kind == "StayByCaster" && (o.caster == null || o.caster.Dead || o.caster.Map != o.pawn.Map || o.pawn.Position.DistanceTo(o.caster.Position) > o.radius)) broken = true;
                if (o.kind == "WorkOrder" && !string.IsNullOrEmpty(o.jobDefName) && (o.pawn.CurJobDef?.defName ?? "") != o.jobDefName) broken = true;

                if (now >= o.expireTick)
                {
                    if (o.kind == "ManaLoan" && o.loanAmount > 0f)
                    {
                        CompManaCast mana = o.pawn.TryGetComp<CompManaCast>();
                        if (mana == null || !mana.TrySpend(o.loanAmount))
                        {
                            mana?.SetMana(0f);
                            broken = true;
                        }
                    }
                    if (!broken) { oaths.RemoveAt(i); continue; }
                }

                if (broken)
                {
                    oaths.RemoveAt(i);
                    AwakeningAndControlUtil.RemoveHediff(o.pawn, ConcordanceDefOf.MOC_OathHold);
                    AwakeningAndControlUtil.RemoveHediff(o.pawn, ConcordanceDefOf.MOC_OathWork);
                    AwakeningAndControlUtil.RemoveHediff(o.pawn, ConcordanceDefOf.MOC_OathManaLoan);
                    o.pawn.health.AddHediff(ConcordanceDefOf.MOC_BrokenOath);
                    MoteMaker.ThrowText(o.pawn.DrawPos, o.pawn.Map, "Oath Broken!", Color.red, 3f);
                }
            }

            // 3. Collect Dream Wake Debt when timer elapses
            for (int i = dreamDebts.Count - 1; i >= 0; i--)
            {
                DreamDebtEntry d = dreamDebts[i];
                if (d.pawn == null || d.pawn.Dead) { dreamDebts.RemoveAt(i); continue; }
                if (now >= d.dueTick)
                {
                    if (d.pawn.needs?.rest != null)
                        d.pawn.needs.rest.CurLevel = Mathf.Max(0f, d.pawn.needs.rest.CurLevel - d.amount);
                    dreamDebts.RemoveAt(i);
                }
            }

            // 4. Auto-trigger Antidote Depot & re-evaluate active Surrender Offers
            Map currentMap = Find.CurrentMap;
            if (currentMap == null) return;
            foreach (Pawn p in currentMap.mapPawns.AllPawnsSpawned)
            {
                if (p.Dead || p.health?.hediffSet == null) continue;
                if (ConcordanceDefOf.MOC_AntidoteDepot != null && p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_AntidoteDepot))
                {
                    Hediff tox = p.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.ToxicBuildup);
                    if (tox != null && tox.Severity >= 0.05f)
                    {
                        tox.Severity = Mathf.Max(0f, tox.Severity - 0.35f);
                        AwakeningAndControlUtil.RemoveHediff(p, ConcordanceDefOf.MOC_AntidoteDepot);
                        MoteMaker.ThrowText(p.DrawPos, p.Map, "Antidote!", new Color(0.45f, 0.90f, 0.40f), 2.5f);
                    }
                }
                if (ConcordanceDefOf.MOC_SurrenderOffer != null && p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_SurrenderOffer)
                    && !p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_Surrendering))
                {
                    ResolveUtility.TrySurrender(p, null, 38f, allowHealthy: true);
                }
            }
        }
    }

    // =========================================================================
    // Furniture & Building Comps
    // =========================================================================

    /// <summary>Calming brazier: lowers break risk, restores serenity & boosts nearby mana regen.</summary>
    public class CompSerenityBrazier : ThingComp
    {
        public CompProperties_SerenityBrazier Props => (CompProperties_SerenityBrazier)props;
        private int nextTick;

        public override void CompTick()
        {
            if (!parent.Spawned || parent.Map == null) return;
            int now = Find.TickManager.TicksGame;
            if (now < nextTick) return;
            nextTick = now + Props.intervalTicks;

            CompRefuelable fuel = parent.TryGetComp<CompRefuelable>();
            if (fuel != null && !fuel.HasFuel) return;

            foreach (Pawn p in parent.Map.mapPawns.AllPawnsSpawned)
            {
                if (p == null || p.Dead || p.HostileTo(Faction.OfPlayer)) continue;
                if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_SerenityAura, Props.serenityDurationSeconds, 1f);
                CompManaCast mana = p.TryGetComp<CompManaCast>();
                if (mana != null) mana.SetMana(mana.Mana + Props.manaRegenBonus);
            }
        }
    }

    /// <summary>Stasis Anchor: suppresses nearby prisoners & gently sedates escaping captives.</summary>
    public class CompStasisAnchor : ThingComp
    {
        public CompProperties_StasisAnchor Props => (CompProperties_StasisAnchor)props;
        private int nextTick;

        public override void CompTick()
        {
            if (!parent.Spawned || parent.Map == null) return;
            int now = Find.TickManager.TicksGame;
            if (now < nextTick) return;
            nextTick = now + Props.intervalTicks;

            CompRefuelable fuel = parent.TryGetComp<CompRefuelable>();
            if (fuel != null && !fuel.HasFuel) return;

            foreach (Pawn p in parent.Map.mapPawns.AllPawnsSpawned)
            {
                if (p == null || p.Dead) continue;
                if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                if (p.IsPrisonerOfColony || p.HostileTo(Faction.OfPlayer))
                {
                    if (p.InMentalState || (p.guest != null && !p.guest.PrisonerIsSecure))
                    {
                        AwakeningAndControlUtil.ApplySedation(p, Props.sedateTickAdd * 0.5f);
                    }
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_Shackled, 20f, 0.8f);
                }
            }
        }
    }

    /// <summary>Mana Battery: passively stores ambient mana; mages can Deposit or Absorb mana via Gizmo!</summary>
    public class CompManaBattery : ThingComp
    {
        public CompProperties_ManaBattery Props => (CompProperties_ManaBattery)props;
        public float storedMana;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref storedMana, "storedMana", 0f);
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned) return;
            float add = Props.passiveChargePerHour / 10f; // 10 TickRare per hour
            storedMana = Mathf.Min(Props.maxStoredMana, storedMana + add);
        }

        public override string CompInspectStringExtra()
        {
            return "MOC_Inspect_ManaBattery".Translate(storedMana.ToString("0"), Props.maxStoredMana.ToString("0"));
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_BatteryAbsorb".Translate(),
                defaultDesc = "MOC_Gizmo_BatteryAbsorb_Desc".Translate(Props.transferAmount.ToString("0")),
                icon = ContentFinder<Texture2D>.Get("Things/Item/Resource/ManaCrafting/MO_ManaCrystal", false) ?? BaseContent.BadTex,
                action = () =>
                {
                    Pawn mage = FindNearestColonistMage();
                    if (mage == null)
                    {
                        Messages.Message("MOC_Msg_NoMageNearby".Translate(), parent, MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    CompManaCast mana = mage.TryGetComp<CompManaCast>();
                    float take = Mathf.Min(Props.transferAmount, storedMana, Mathf.Max(0f, mana.MaxMana - mana.Mana));
                    if (take <= 0.1f) return;
                    storedMana -= take;
                    mana.SetMana(mana.Mana + take);
                    FleckMaker.ThrowLightningGlow(mage.Position.ToVector3Shifted(), parent.Map, 1.1f);
                }
            };

            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_BatteryStore".Translate(),
                defaultDesc = "MOC_Gizmo_BatteryStore_Desc".Translate(Props.transferAmount.ToString("0")),
                icon = ContentFinder<Texture2D>.Get("Things/Item/Resource/ManaCrafting/MO_ManaCrystal", false) ?? BaseContent.BadTex,
                action = () =>
                {
                    Pawn mage = FindNearestColonistMage();
                    if (mage == null)
                    {
                        Messages.Message("MOC_Msg_NoMageNearby".Translate(), parent, MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    CompManaCast mana = mage.TryGetComp<CompManaCast>();
                    float room = Props.maxStoredMana - storedMana;
                    float give = Mathf.Min(Props.transferAmount, room, mana.Mana);
                    if (give <= 0.1f || !mana.TrySpend(give)) return;
                    storedMana += give;
                    FleckMaker.ThrowLightningGlow(parent.Position.ToVector3Shifted(), parent.Map, 1.1f);
                }
            };
        }

        private Pawn FindNearestColonistMage()
        {
            if (parent.Map == null) return null;
            return parent.Map.mapPawns.FreeColonistsSpawned
                .Where(p => !p.Dead && !p.Downed && AwakeningAndControlUtil.IsAlreadyMage(p) && p.Position.DistanceTo(parent.Position) <= 10f)
                .OrderBy(p => p.Position.DistanceTo(parent.Position))
                .FirstOrDefault();
        }
    }

    /// <summary>Awakening Cradle (Bed): legally and safely awakens a non-mage colonist resting inside!</summary>
    public class CompAwakeningCradle : ThingComp
    {
        public CompProperties_AwakeningCradle Props => (CompProperties_AwakeningCradle)props;
        private bool active;
        private int progressTicks;
        private Pawn occupant;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref active, "active", false);
            Scribe_Values.Look(ref progressTicks, "progressTicks", 0);
            Scribe_References.Look(ref occupant, "occupant");
        }

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!active || !parent.Spawned || !(parent is Building_Bed bed)) return;

            Pawn cur = bed.CurOccupants.FirstOrDefault();
            if (cur == null || cur != occupant || cur.Dead)
            {
                if (cur == null) return; // wait until they lie back down
                occupant = cur;
            }

            if (AwakeningAndControlUtil.IsAlreadyMage(occupant))
            {
                active = false;
                progressTicks = 0;
                return;
            }

            progressTicks += 250;
            if (progressTicks >= Props.durationTicks)
            {
                active = false;
                progressTicks = 0;
                AwakeningAndControlUtil.LegalAwaken(occupant, Props.bonusPoints, 4f, 0.25f, null, true, "cradle");
                FleckMaker.ThrowLightningGlow(parent.Position.ToVector3Shifted(), parent.Map, 2.2f);
                occupant = null;
            }
        }

        public override string CompInspectStringExtra()
        {
            if (!active) return "MOC_Inspect_CradleIdle".Translate();
            float pct = Mathf.Clamp01((float)progressTicks / Mathf.Max(1, Props.durationTicks));
            return "MOC_Inspect_CradleActive".Translate((occupant?.LabelShortCap ?? "???").Named("PAWN"), pct.ToStringPercent().Named("PCT"));
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = active ? "MOC_Gizmo_CradleCancel".Translate() : "MOC_Gizmo_CradleStart".Translate(),
                defaultDesc = "MOC_Gizmo_CradleStart_Desc".Translate(Props.crystalCost.ToString()),
                icon = ContentFinder<Texture2D>.Get("Things/Item/Resource/ManaCrafting/MO_ManaCrystal", false) ?? BaseContent.BadTex,
                action = () =>
                {
                    if (active)
                    {
                        active = false;
                        progressTicks = 0;
                        occupant = null;
                        return;
                    }
                    if (!(parent is Building_Bed bed)) return;
                    Pawn cur = bed.CurOccupants.FirstOrDefault();
                    if (cur == null)
                    {
                        Messages.Message("MOC_Msg_CradleEmpty".Translate(), parent, MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    if (AwakeningAndControlUtil.IsAlreadyMage(cur))
                    {
                        Messages.Message("MOC_Err_AlreadyLicensedMage".Translate(), parent, MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    if (!ConsumeManaCrystals(parent.Map, Props.crystalCost))
                    {
                        Messages.Message("MOC_Msg_NeedCrystals".Translate(Props.crystalCost.Named("N")), parent, MessageTypeDefOf.RejectInput, false);
                        return;
                    }
                    occupant = cur;
                    progressTicks = 0;
                    active = true;
                    Messages.Message("MOC_Msg_CradleStarted".Translate(cur.LabelShortCap.Named("PAWN")), cur, MessageTypeDefOf.NeutralEvent);
                }
            };
        }

        private static bool ConsumeManaCrystals(Map map, int count)
        {
            ThingDef crystalDef = ConcordanceDefOf.MO_ManaCrystal;
            if (map == null || crystalDef == null) return false;
            var stacks = map.listerThings.ThingsOfDef(crystalDef).Where(t => !t.IsForbidden(Faction.OfPlayer)).ToList();
            if (stacks.Sum(t => t.stackCount) < count) return false;
            int rem = count;
            foreach (Thing st in stacks)
            {
                if (rem <= 0) break;
                int take = Mathf.Min(rem, st.stackCount);
                st.SplitOff(take).Destroy();
                rem -= take;
            }
            return true;
        }
    }

    /// <summary>Core Extractor: ILLEGAL station that rips a mana core from a nearby captive mage into a StolenCoreShard.</summary>
    public class CompCoreExtractor : ThingComp
    {
        public CompProperties_CoreExtractor Props => (CompProperties_CoreExtractor)props;

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_ExtractCore".Translate(),
                defaultDesc = "MOC_Gizmo_ExtractCore_Desc".Translate(Props.starCost.ToString("0.0")),
                icon = ContentFinder<Texture2D>.Get("Things/Item/Resource/ManaCrafting/MO_ManaCrystal", false) ?? BaseContent.BadTex,
                action = () =>
                {
                    if (parent.Map == null) return;
                    Pawn victim = parent.Map.mapPawns.AllPawnsSpawned
                        .Where(p => !p.Dead && (p.IsPrisonerOfColony || (p.Downed && p.HostileTo(Faction.OfPlayer))))
                        .Where(p => p.Position.DistanceTo(parent.Position) <= 6.5f)
                        .FirstOrDefault(p => AwakeningAndControlUtil.IsAlreadyMage(p) && p.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_HollowedCore) != true);

                    if (victim == null)
                    {
                        Messages.Message("MOC_Msg_NoCaptiveMage".Translate(), parent, MessageTypeDefOf.RejectInput, false);
                        return;
                    }

                    CompManaCore core = victim.TryGetComp<CompManaCore>();
                    string aff = core.Affinity ?? core.TakeOwn() ?? CompManaCore.RollAffinity();
                    core.TakeOwn();

                    ThingDef shardDef = Props.shardDef ?? ConcordanceDefOf.MOC_StolenCoreShard;
                    Thing shard = ThingMaker.MakeThing(shardDef);
                    CompStolenCoreShard shardComp = shard.TryGetComp<CompStolenCoreShard>();
                    if (shardComp != null)
                    {
                        shardComp.storedAffinity = aff;
                        shardComp.victimName = victim.LabelShortCap;
                    }
                    GenPlace.TryPlaceThing(shard, parent.Position, parent.Map, ThingPlaceMode.Near);

                    AwakeningAndControlUtil.AddTimedHediff(victim, ConcordanceDefOf.MOC_HollowedCore, -1f, 1.0f);
                    if (Rand.Chance(Props.killChance))
                    {
                        victim.Kill(new DamageInfo(DamageDefOf.Cut, 999f));
                    }
                    else
                    {
                        AwakeningAndControlUtil.ApplySedation(victim, 0.9f);
                    }

                    TraitDef psycho = DefDatabase<TraitDef>.GetNamedSilentFail("Psychopath");
                    foreach (Pawn col in parent.Map.mapPawns.FreeColonistsSpawned)
                    {
                        if (psycho != null && col.story?.traits?.HasTrait(psycho) == true) continue;
                        if (ConcordanceDefOf.MOC_Thought_ExtractedCoreWitness != null)
                            col.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_ExtractedCoreWitness);
                    }

                    Pawn blamed = parent.Map.mapPawns.FreeColonistsSpawned
                        .OrderBy(p => p.Position.DistanceTo(parent.Position))
                        .FirstOrDefault();
                    if (blamed != null)
                    {
                        GameComponent_Notoriety.Raise(blamed, Props.starCost * ConcordanceMod.Settings.illegalStarMultiplier,
                            "MOC_Council_CoreExtracted".Translate(blamed.LabelShortCap.Named("PAWN"), victim.LabelShortCap.Named("VICTIM")));
                    }
                    Messages.Message("MOC_Msg_CoreExtracted".Translate(victim.LabelShortCap.Named("VICTIM"), Affinities.Label(aff).Named("AFF")),
                        parent, MessageTypeDefOf.NegativeEvent);
                }
            };
        }
    }

    /// <summary>Concordance Floor Rune: proximity trap inscribed by the Runes school.</summary>
    public class CompConcordanceRune : ThingComp
    {
        public CompProperties_ConcordanceRune Props => (CompProperties_ConcordanceRune)props;
        private Pawn owner;
        private int expireTick;
        private float potency = 1f;
        private bool detonated;

        public void InitializeRune(Pawn caster, int lifeTicks, float casterPotency)
        {
            owner = caster;
            expireTick = Find.TickManager.TicksGame + lifeTicks;
            potency = Mathf.Max(0.5f, casterPotency);
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_References.Look(ref owner, "owner");
            Scribe_Values.Look(ref expireTick, "expireTick", 0);
            Scribe_Values.Look(ref potency, "potency", 1f);
        }

        public override void CompTick()
        {
            if (detonated || !parent.Spawned || parent.Map == null) return;
            int now = Find.TickManager.TicksGame;
            if (expireTick > 0 && now >= expireTick)
            {
                parent.Destroy(DestroyMode.Vanish);
                return;
            }
            if (now % 30 != 0) return;

            bool triggered = parent.Map.mapPawns.AllPawnsSpawned.Any(p =>
                p != null && !p.Dead && p.HostileTo(parent.Faction ?? Faction.OfPlayer) &&
                p.Position.DistanceTo(parent.Position) <= 1.8f);
            if (triggered) Detonate(false);
        }

        public void Detonate(bool forced)
        {
            if (detonated || !parent.Spawned || parent.Map == null) return;
            detonated = true;
            Map map = parent.Map;
            IntVec3 pos = parent.Position;
            float r = Props.radius * Mathf.Pow(potency, 0.25f);

            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == null || p.Dead || !p.HostileTo(parent.Faction ?? Faction.OfPlayer)) continue;
                if (p.Position.DistanceTo(pos) > r) continue;

                if (Props.runeKind == "Drain")
                {
                    CompManaCast m = p.TryGetComp<CompManaCast>();
                    if (m != null) m.SetMana(Mathf.Max(0f, m.Mana - 75f * potency));
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_ManaSiphoned, 25f, 1f);
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_TruceSilence, 12f, 1f);
                }
                else if (Props.runeKind == "Pacify")
                {
                    AwakeningAndControlUtil.ApplySedation(p, 0.6f * ConcordanceMod.Settings.nonLethalSedatePower);
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_Shackled, 25f, 1f);
                    AwakeningAndControlUtil.MarkForCapture(p);
                }
                else
                {
                    p.stances?.stunner?.StunFor(Mathf.RoundToInt((forced ? 300 : 210) * Mathf.Sqrt(potency)), owner, false, true);
                    p.TakeDamage(new DamageInfo(DamageDefOf.Stun, 12f * potency, 0f, -1f, owner));
                }
            }
            FleckMaker.ThrowLightningGlow(pos.ToVector3Shifted(), map, 2.2f);
            parent.Destroy(DestroyMode.Vanish);
        }
    }

    /// <summary>Dreamweave Bed: restores mana and extra rest while sleeping.</summary>
    public class CompManaBed : ThingComp
    {
        public CompProperties_ManaBed Props => (CompProperties_ManaBed)props;

        public override void CompTickRare()
        {
            base.CompTickRare();
            if (!parent.Spawned || !(parent is Building_Bed bed)) return;
            foreach (Pawn p in bed.CurOccupants)
            {
                if (p == null || p.Dead) continue;
                CompManaCast mana = p.TryGetComp<CompManaCast>();
                if (mana != null) mana.SetMana(mana.Mana + Props.manaRestorePerTickRare);
                if (p.needs?.rest != null) p.needs.rest.CurLevel = Mathf.Min(1f, p.needs.rest.CurLevel + Props.restRestoreBonus);
            }
        }
    }

    /// <summary>Aether Lamp: gentle mood comfort aura for nearby colonists.</summary>
    public class CompAuraLamp : ThingComp
    {
        public CompProperties_AuraLamp Props => (CompProperties_AuraLamp)props;
        private int nextTick;

        public override void CompTick()
        {
            if (!parent.Spawned || parent.Map == null) return;
            int now = Find.TickManager.TicksGame;
            if (now < nextTick) return;
            nextTick = now + Props.intervalTicks;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) <= Props.radius && ConcordanceDefOf.MOC_Thought_Serenity != null)
                    p.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
            }
        }
    }

    /// <summary>Holographic Decoy beacon spawned by Mirage spells: distracts & dazzles nearby foes on expiration.</summary>
    public class CompConcordanceDecoy : ThingComp
    {
        public CompProperties_ConcordanceDecoy Props => (CompProperties_ConcordanceDecoy)props;
        private int expireTick;

        public void SetLifetime(int ticks)
        {
            expireTick = Find.TickManager.TicksGame + ticks;
        }

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref expireTick, "expireTick", 0);
        }

        public override void CompTick()
        {
            if (!parent.Spawned || parent.Map == null) return;
            int now = Find.TickManager.TicksGame;
            if (expireTick > 0 && now >= expireTick)
            {
                foreach (Pawn p in parent.Map.mapPawns.AllPawnsSpawned.ToList())
                {
                    if (p == null || p.Dead || !p.HostileTo(parent.Faction ?? Faction.OfPlayer)) continue;
                    if (p.Position.DistanceTo(parent.Position) <= Props.dazzleRadius)
                    {
                        AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_Dazzled, 10f, 1f);
                        p.stances?.stunner?.StunFor(120, null, false, true);
                    }
                }
                FleckMaker.ThrowLightningGlow(parent.Position.ToVector3Shifted(), parent.Map, 2.0f);
                parent.Destroy(DestroyMode.Vanish);
            }
        }
    }
}
