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
    // CompProperties for V2 items, buildings & cross-DLC structures
    // =========================================================================

    public class CompProperties_GuildApprentice : CompProperties_UseEffect
    {
        public int bonusPoints = 1;
        public CompProperties_GuildApprentice() => compClass = typeof(CompUseEffect_GuildApprentice);
    }

    public class CompProperties_BloodFocus : CompProperties_UseEffect
    {
        public int bonusPoints = 4;
        public float councilStars = 2.2f;
        public int recoilTicks = 180000; // 3 game days
        public CompProperties_BloodFocus() => compClass = typeof(CompUseEffect_BloodFocus);
    }

    public class CompProperties_RecoilTonic : CompProperties_UseEffect
    {
        public int reduceTicks = 60000; // 1 game day
        public CompProperties_RecoilTonic() => compClass = typeof(CompUseEffect_RecoilTonic);
    }

    public class CompProperties_RuneContourNode : CompProperties
    {
        public float linkRange = 12f;
        public CompProperties_RuneContourNode() => compClass = typeof(CompRuneContourNode);
    }

    public class CompProperties_RuneWallPanel : CompProperties
    {
        public float scanRadius = 35f;
        public CompProperties_RuneWallPanel() => compClass = typeof(CompRuneWallPanel);
    }

    public class CompProperties_MirrorFacet : CompProperties
    {
        public float interceptChance = 0.60f;
        public CompProperties_MirrorFacet() => compClass = typeof(CompMirrorFacet);
    }

    public class CompProperties_Dreamcatcher : CompProperties
    {
        public float radius = 3.5f;
        public CompProperties_Dreamcatcher() => compClass = typeof(CompDreamcatcherHeadboard);
    }

    public class CompProperties_NegotiationTable : CompProperties
    {
        public float repGainPerRelease = 12f;
        public CompProperties_NegotiationTable() => compClass = typeof(CompNegotiationTable);
    }

    public class CompProperties_TarPatch : CompProperties
    {
        public int lifeTicks = 3600;
        public CompProperties_TarPatch() => compClass = typeof(CompTarPatch);
    }

    public class CompProperties_AnomalyPylon : CompProperties
    {
        public float radius = 8f;
        public CompProperties_AnomalyPylon() => compClass = typeof(CompAnomalyPylon);
    }

    public class CompProperties_OdysseyCondenser : CompProperties
    {
        public float ticksPerCrystal = 60000f;
        public CompProperties_OdysseyCondenser() => compClass = typeof(CompOdysseyCondenser);
    }

    public class CompProperties_GravAnchorPylon : CompProperties
    {
        public float radius = 12f;
        public CompProperties_GravAnchorPylon() => compClass = typeof(CompGravAnchorPylon);
    }

    public class CompProperties_BiotechMechCharger : CompProperties
    {
        public float radius = 7f;
        public CompProperties_BiotechMechCharger() => compClass = typeof(CompBiotechMechCharger);
    }

    public class CompProperties_RoyaltyPsyAltar : CompProperties
    {
        public float radius = 9f;
        public CompProperties_RoyaltyPsyAltar() => compClass = typeof(CompRoyaltyPsyAltar);
    }

    public class CompProperties_ManaFlask : CompProperties_UseEffect
    {
        public float manaRestore = 100f;
        public float restRestore = 0.20f;
        public float heatReduction = 0f;
        public CompProperties_ManaFlask() => compClass = typeof(CompUseEffect_ManaFlask);
    }

    public class CompUseEffect_ManaFlask : CompUseEffect
    {
        private CompProperties_ManaFlask Props => (CompProperties_ManaFlask)props;

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            CompManaCast cast = usedBy?.TryGetComp<CompManaCast>();
            if (cast != null) cast.SetMana(cast.Mana + Props.manaRestore);
            if (Props.restRestore > 0f && usedBy?.needs?.rest != null)
                usedBy.needs.rest.CurLevel = Mathf.Min(1f, usedBy.needs.rest.CurLevel + Props.restRestore);
            if (Props.heatReduction > 0f && usedBy != null)
                AwakeningAndControlUtil.ReduceCouncilHeat(Props.heatReduction, "MOC_Council_Legalized".Translate(usedBy.LabelShortCap.Named("PAWN")));
        }
    }

    // =========================================================================
    // V2 Awakening & Tonic Use Effects
    // =========================================================================

    public class CompUseEffect_GuildApprentice : CompUseEffect
    {
        private CompProperties_GuildApprentice Props => (CompProperties_GuildApprentice)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (p.TryGetComp<CompManaCore>() == null) return "MOC_Err_NoCore".Translate();
            if (AwakeningAndControlUtil.IsAlreadyMage(p)) return "MOC_Err_AlreadyLicensedMage".Translate();
            return true;
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            CompManaCore core = usedBy.TryGetComp<CompManaCore>();
            if (core == null) return;
            core.Awaken(true);
            AwakeningAndControlUtil.SetCoreAffinity(core, "Mana");
            AwakeningAndControlUtil.GrantBonusSpellPoints(core, Props.bonusPoints);
            Hediff lic = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_GuildRegistered, usedBy);
            usedBy.health.AddHediff(lic);
            if (ConcordanceDefOf.MOC_Thought_LegalAwakening != null)
                usedBy.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_LegalAwakening);
            Messages.Message("MOC_Msg_GuildAwakened".Translate(usedBy.LabelShortCap.Named("PAWN")), usedBy, MessageTypeDefOf.PositiveEvent);
        }
    }

    public class CompUseEffect_BloodFocus : CompUseEffect
    {
        private CompProperties_BloodFocus Props => (CompProperties_BloodFocus)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (p.TryGetComp<CompManaCore>() == null) return "MOC_Err_NoCore".Translate();
            if (AwakeningAndControlUtil.IsAlreadyMage(p)) return "MOC_Err_AlreadyLicensedMage".Translate();
            return true;
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            CompManaCore core = usedBy.TryGetComp<CompManaCore>();
            if (core == null) return;
            string[] rares = { "Rift", "Dream", "Oath", "Gravity", "Blood" };
            string aff = rares[Rand.Range(0, rares.Length)];
            core.Awaken(true);
            AwakeningAndControlUtil.SetCoreAffinity(core, aff, grantExtraSlot: true);
            AwakeningAndControlUtil.GrantBonusSpellPoints(core, Props.bonusPoints);
            AwakeningAndControlUtil.RemoveHediff(usedBy, ConcordanceDefOf.MOC_LicensedMage);
            usedBy.health.AddHediff(HediffMaker.MakeHediff(ConcordanceDefOf.MOC_UnregisteredCore, usedBy));
            Hediff recoil = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_AwakeningRecoil, usedBy);
            HediffComp_Disappears disp = recoil.TryGetComp<HediffComp_Disappears>();
            if (disp != null) disp.ticksToDisappear = Props.recoilTicks;
            usedBy.health.AddHediff(recoil);
            GameComponent_Notoriety.Raise(usedBy, Props.councilStars * ConcordanceMod.Settings.illegalStarMultiplier,
                "MOC_Council_BloodFocus".Translate(usedBy.LabelShortCap.Named("PAWN")));
            Messages.Message("MOC_Msg_BloodFocusUsed".Translate(usedBy.LabelShortCap.Named("PAWN"), aff.Named("AFF")), usedBy, MessageTypeDefOf.NegativeEvent);
        }
    }

    public class CompUseEffect_RecoilTonic : CompUseEffect
    {
        private CompProperties_RecoilTonic Props => (CompProperties_RecoilTonic)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (p?.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_AwakeningRecoil) != true)
                return "MOC_Err_NoRecoil".Translate();
            return true;
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            Hediff rec = usedBy.health.hediffSet.GetFirstHediffOfDef(ConcordanceDefOf.MOC_AwakeningRecoil);
            HediffComp_Disappears d = rec?.TryGetComp<HediffComp_Disappears>();
            if (d != null)
            {
                d.ticksToDisappear = Mathf.Max(600, d.ticksToDisappear - Props.reduceTicks);
            }
            Messages.Message("MOC_Msg_RecoilEased".Translate(usedBy.LabelShortCap.Named("PAWN")), usedBy, MessageTypeDefOf.PositiveEvent);
        }
    }

    // =========================================================================
    // Rune Contour Node (Filters, Door Bolts, Fire Ring, Quarantine, Feedback)
    // =========================================================================

    public class CompRuneContourNode : ThingComp
    {
        private CompProperties_RuneContourNode Props => (CompProperties_RuneContourNode)props;

        public Pawn owner;
        public string nodeKind = "Fire"; // Fire | Snare | Heal | Feed | Signal | FireRing | Quarantine
        public string filterMode = "Hostiles"; // Hostiles | Allies | Animals | All
        public float charge = 100f;
        public int expireTick;
        public int pendingDelayTicks;
        public bool feedbackWarning;
        public int triggerCount;

        public override void PostExposeData()
        {
            Scribe_References.Look(ref owner, "owner");
            Scribe_Values.Look(ref nodeKind, "nodeKind", "Fire");
            Scribe_Values.Look(ref filterMode, "filterMode", "Hostiles");
            Scribe_Values.Look(ref charge, "charge", 100f);
            Scribe_Values.Look(ref expireTick, "expireTick", 0);
            Scribe_Values.Look(ref pendingDelayTicks, "pendingDelayTicks", 0);
            Scribe_Values.Look(ref feedbackWarning, "feedbackWarning", false);
            Scribe_Values.Look(ref triggerCount, "triggerCount", 0);
        }

        private bool MatchesFilter(Pawn p)
        {
            if (p == null || p.Dead) return false;
            switch (filterMode)
            {
                case "Hostiles": return p.HostileTo(Faction.OfPlayer);
                case "Allies": return p.Faction == Faction.OfPlayer;
                case "Animals": return p.RaceProps.Animal;
                default: return true;
            }
        }

        public bool ManualPulse()
        {
            if (parent.Map == null || charge < 20f) return false;
            charge -= 20f;
            triggerCount++;
            feedbackWarning = false;

            if (nodeKind == "FireRing")
            {
                foreach (Fire f in GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, 3.5f, true).OfType<Fire>().ToList())
                    f.Destroy();
                return true;
            }
            if (nodeKind == "Quarantine")
            {
                foreach (Filth fi in GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, 3.0f, true).OfType<Filth>().ToList())
                    fi.Destroy();
                return true;
            }
            if (nodeKind == "Signal")
            {
                bool blocked = false;
                var closeM = HarmonyLib.AccessTools.Method(typeof(Building_Door), "DoorTryClose");
                foreach (Building_Door door in GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, 5f, true).OfType<Building_Door>())
                {
                    if (door.BlockedOpenMomentary) { blocked = true; continue; }
                    if (door.Open) closeM?.Invoke(door, null);
                }
                if (blocked)
                {
                    feedbackWarning = true;
                    charge += 20f; // Feedback signal holds charge!
                    return false;
                }
                return true;
            }

            foreach (Pawn p in parent.Map.mapPawns.AllPawnsSpawned.Where(x => x.Position.DistanceTo(parent.Position) <= 3.2f && MatchesFilter(x)).ToList())
            {
                if (nodeKind == "Fire")
                    p.TakeDamage(new DamageInfo(DamageDefOf.Burn, 14f, 0.25f, -1f, owner));
                else if (nodeKind == "Snare")
                    AwakeningAndControlUtil.ApplySedation(p, 0.30f * ConcordanceMod.Settings.nonLethalSedatePower);
                else if (nodeKind == "Heal")
                    p.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault()?.Heal(12f);
                else if (nodeKind == "Feed")
                {
                    CompManaCast fm = p.TryGetComp<CompManaCast>();
                    if (fm != null) fm.SetMana(fm.Mana + 22f);
                }
            }
            FleckMaker.ThrowLightningGlow(parent.DrawPos, parent.Map, 1.4f);
            return true;
        }

        public override void CompTick()
        {
            if (parent.Map == null || !parent.IsHashIntervalTick(45)) return;
            if (expireTick > 0 && Find.TickManager.TicksGame >= expireTick)
            {
                parent.Destroy();
                return;
            }
            charge = Mathf.Min(100f, charge + 1.5f);

            if (nodeKind == "FireRing" && GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, 3.2f, true).OfType<Fire>().Any())
                ManualPulse();
            else if (nodeKind == "Quarantine" && GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, 2.5f, true).OfType<Filth>().Any())
                ManualPulse();
            else if (parent.Map.mapPawns.AllPawnsSpawned.Any(p => p.Position.DistanceTo(parent.Position) <= 2.1f && MatchesFilter(p)))
                ManualPulse();
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_CycleFilter".Translate(filterMode),
                defaultDesc = "MOC_Gizmo_CycleFilter_Desc".Translate(),
                icon = TexCommand.ToggleVent,
                action = () =>
                {
                    string[] modes = { "Hostiles", "Allies", "Animals", "All" };
                    int i = Array.IndexOf(modes, filterMode);
                    filterMode = modes[(i + 1) % modes.Length];
                }
            };
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_PulseNode".Translate(),
                defaultDesc = "MOC_Gizmo_PulseNode_Desc".Translate(),
                icon = TexCommand.Attack,
                action = () => ManualPulse()
            };
        }

        public override string CompInspectStringExtra()
        {
            return $"Node: {nodeKind} | Filter: {filterMode} | Charge: {charge:F0}%" + (feedbackWarning ? " [BLOCKED - Charge Held]" : "");
        }

        public override void PostDrawExtraSelectionOverlays()
        {
            ThingDef nd = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ContourNode");
            if (nd == null || parent.Map == null) return;
            foreach (Thing other in parent.Map.listerThings.ThingsOfDef(nd))
            {
                if (other == parent || other.Position.DistanceTo(parent.Position) > Props.linkRange) continue;
                CompRuneContourNode oc = other.TryGetComp<CompRuneContourNode>();
                if (oc != null && oc.owner == owner)
                    GenDraw.DrawLineBetween(parent.DrawPos, other.DrawPos, SimpleColor.Yellow);
            }
        }
    }

    // Wall panel allowing NON-MAGE colonists to trigger authorised contour nodes!
    public class CompRuneWallPanel : ThingComp
    {
        private CompProperties_RuneWallPanel Props => (CompProperties_RuneWallPanel)props;

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_WallPanelFire".Translate(),
                defaultDesc = "MOC_Gizmo_WallPanelFire_Desc".Translate(),
                icon = TexCommand.FireAtWill,
                action = () =>
                {
                    ThingDef nd = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ContourNode");
                    if (nd == null || parent.Map == null) return;
                    int fired = 0;
                    foreach (Thing t in parent.Map.listerThings.ThingsOfDef(nd))
                    {
                        if (t.Position.DistanceTo(parent.Position) <= Props.scanRadius)
                        {
                            if (t.TryGetComp<CompRuneContourNode>()?.ManualPulse() == true) fired++;
                        }
                    }
                    Messages.Message("MOC_Msg_PanelTriggered".Translate(fired), parent, MessageTypeDefOf.NeutralEvent);
                }
            };
        }
    }

    // =========================================================================
    // Manual Rotating Mirror Facet (Refract / Matte / Solar / Periscope)
    // =========================================================================

    public class CompMirrorFacet : ThingComp
    {
        public string mode = "Refract"; // Refract | Matte | Solar | Periscope
        public int angleDeg = 0;

        public override void PostExposeData()
        {
            Scribe_Values.Look(ref mode, "mode", "Refract");
            Scribe_Values.Look(ref angleDeg, "angleDeg", 0);
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_RotateMirror".Translate(angleDeg),
                icon = TexCommand.Install,
                action = () =>
                {
                    angleDeg = (angleDeg + 45) % 360;
                    parent.Rotation = Rot4.FromAngleFlat(angleDeg);
                }
            };
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_MirrorMode".Translate(mode),
                icon = TexCommand.ToggleVent,
                action = () =>
                {
                    string[] modes = { "Refract", "Matte", "Solar", "Periscope" };
                    int i = Array.IndexOf(modes, mode);
                    mode = modes[(i + 1) % modes.Length];
                }
            };
        }

        public override string CompInspectStringExtra() => $"Mirror mode: {mode} | Angle: {angleDeg}°";

        public override void PostDrawExtraSelectionOverlays()
        {
            ThingDef md = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_MirrorFacet");
            if (md == null || parent.Map == null) return;
            foreach (Thing other in parent.Map.listerThings.ThingsOfDef(md))
            {
                if (other == parent || other.Position.DistanceTo(parent.Position) > 18f) continue;
                if (GenSight.LineOfSight(parent.Position, other.Position, parent.Map))
                    GenDraw.DrawLineBetween(parent.DrawPos, other.DrawPos, SimpleColor.Magenta);
            }
        }
    }

    // =========================================================================
    // Dreamcatcher Headboard & Negotiation Table & Tar Patch
    // =========================================================================

    public class CompDreamcatcherHeadboard : ThingComp
    {
        private CompProperties_Dreamcatcher Props => (CompProperties_Dreamcatcher)props;
        private int lastHarvestTick;

        public override void PostExposeData()
        {
            Scribe_Values.Look(ref lastHarvestTick, "lastHarvestTick", 0);
        }

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            int now = Find.TickManager.TicksGame;
            if (now - lastHarvestTick < 25000) return;

            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) > Props.radius || p.Awake()) continue;
                if ((p.needs?.rest?.CurLevel ?? 0f) >= 0.90f)
                {
                    ThingDef dc = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_DreamCrystal");
                    if (dc != null)
                    {
                        GenPlace.TryPlaceThing(ThingMaker.MakeThing(dc), parent.Position, parent.Map, ThingPlaceMode.Near);
                        lastHarvestTick = now;
                        break;
                    }
                }
            }
        }
    }

    public class CompNegotiationTable : ThingComp
    {
        private CompProperties_NegotiationTable Props => (CompProperties_NegotiationTable)props;

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_ParoleCaptive".Translate(),
                defaultDesc = "MOC_Gizmo_ParoleCaptive_Desc".Translate(),
                icon = TexCommand.DesirePower,
                action = () =>
                {
                    if (parent.Map == null) return;
                    Pawn prisoner = parent.Map.mapPawns.PrisonersOfColonySpawned
                        .OrderBy(p => p.Position.DistanceTo(parent.Position))
                        .FirstOrDefault();
                    if (prisoner == null)
                    {
                        Messages.Message("MOC_Msg_NoPrisoner".Translate(), parent, MessageTypeDefOf.RejectInput);
                        return;
                    }
                    Faction f = prisoner.Faction;
                    if (f != null) GameComponent_Concordance.Self?.AdjustWordRep(f, Props.repGainPerRelease);
                    prisoner.guest?.SetGuestStatus(null, GuestStatus.Guest);
                    prisoner.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.PanicFlee);
                    Messages.Message("MOC_Msg_PrisonerParoled".Translate(prisoner.LabelShortCap.Named("PAWN"), (f?.Name ?? "unknown").Named("FACTION")), prisoner, MessageTypeDefOf.PositiveEvent);
                }
            };
        }
    }

    public class CompTarPatch : ThingComp
    {
        private CompProperties_TarPatch Props => (CompProperties_TarPatch)props;
        private int ageTicks;

        public override void PostExposeData() => Scribe_Values.Look(ref ageTicks, "ageTicks", 0);

        public override void CompTick()
        {
            if (parent.Map == null) return;
            ageTicks++;
            if (ageTicks >= Props.lifeTicks) { parent.Destroy(); return; }
            if (!parent.IsHashIntervalTick(40)) return;
            HediffDef slow = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_TarSlow");
            if (slow == null) return;
            foreach (Pawn p in parent.Position.GetThingList(parent.Map).OfType<Pawn>())
            {
                if (!p.Dead && p.health?.hediffSet?.HasHediff(slow) != true)
                    p.health.AddHediff(slow);
            }
        }
    }

    // =========================================================================
    // Cross-DLC Buildings (Anomaly, Odyssey, Biotech, Royalty)
    // =========================================================================

    public class CompAnomalyPylon : ThingComp
    {
        private CompProperties_AnomalyPylon Props => (CompProperties_AnomalyPylon)props;

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            HediffDef aegis = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_VoidMindAegis");
            if (aegis == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) <= Props.radius && p.health?.hediffSet?.HasHediff(aegis) != true)
                    p.health.AddHediff(aegis);
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_ConvertBioferrite".Translate(),
                defaultDesc = "MOC_Gizmo_ConvertBioferrite_Desc".Translate(),
                icon = TexCommand.DesirePower,
                action = () =>
                {
                    ThingDef bf = DefDatabase<ThingDef>.GetNamedSilentFail("Bioferrite");
                    if (bf == null || parent.Map == null) return;
                    Thing found = parent.Map.listerThings.ThingsOfDef(bf).FirstOrDefault(t => t.stackCount >= 5);
                    if (found == null) { Messages.Message("Need 5 Bioferrite.", parent, MessageTypeDefOf.RejectInput); return; }
                    found.SplitOff(5).Destroy();
                    GenPlace.TryPlaceThing(ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal), parent.Position, parent.Map, ThingPlaceMode.Near);
                    FleckMaker.ThrowLightningGlow(parent.DrawPos, parent.Map, 1.5f);
                }
            };
        }
    }

    public class CompOdysseyCondenser : ThingComp
    {
        private CompProperties_OdysseyCondenser Props => (CompProperties_OdysseyCondenser)props;
        private float progress;

        public override void PostExposeData() => Scribe_Values.Look(ref progress, "progress", 0f);

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            // Condenses faster in crisp cold air, high mountain roofs-open tiles, and expeditions!
            float temp = parent.Map.mapTemperature.OutdoorTemp;
            float mult = temp < 0f ? 1.8f : (temp < 15f ? 1.3f : 1.0f);
            if (!parent.Position.Roofed(parent.Map)) mult *= 1.25f;
            progress += 250f * mult;
            if (progress >= Props.ticksPerCrystal)
            {
                progress = 0f;
                Thing c = ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal);
                GenPlace.TryPlaceThing(c, parent.Position, parent.Map, ThingPlaceMode.Near);
            }
        }

        public override string CompInspectStringExtra() => $"Aether condensation: {(progress / Props.ticksPerCrystal) * 100f:F0}%";
    }

    public class CompGravAnchorPylon : ThingComp
    {
        private CompProperties_GravAnchorPylon Props => (CompProperties_GravAnchorPylon)props;

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            HediffDef stab = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_OdysseyStabilized");
            if (stab == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) <= Props.radius)
                {
                    if (!p.health.hediffSet.HasHediff(stab)) p.health.AddHediff(stab);
                    CompManaCast gm = p.TryGetComp<CompManaCast>();
                    if (gm != null) gm.SetMana(gm.Mana + 4f);
                }
            }
        }
    }

    public class CompBiotechMechCharger : ThingComp
    {
        private CompProperties_BiotechMechCharger Props => (CompProperties_BiotechMechCharger)props;

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            foreach (Pawn p in parent.Map.mapPawns.AllPawnsSpawned)
            {
                if (!p.RaceProps.IsMechanoid || p.Faction != Faction.OfPlayer) continue;
                if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                Hediff_Injury inj = p.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault();
                if (inj != null) inj.Heal(6f);
            }
        }
    }

    public class CompRoyaltyPsyAltar : ThingComp
    {
        private CompProperties_RoyaltyPsyAltar Props => (CompProperties_RoyaltyPsyAltar)props;

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            HediffDef psy = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_PsyConcordHarmony");
            if (psy == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                if (p.HasPsylink)
                {
                    if (!p.health.hediffSet.HasHediff(psy)) p.health.AddHediff(psy);
                    p.psychicEntropy?.OffsetPsyfocusDirectly(0.02f);
                }
            }
        }
    }
}
