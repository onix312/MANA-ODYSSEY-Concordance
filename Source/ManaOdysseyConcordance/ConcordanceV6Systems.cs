using System;
using System.Collections.Generic;
using System.Linq;
using ManaOdyssey;
using ManaOdyssey.Core;
using ManaOdyssey.Council;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ManaOdysseyConcordance
{
    // #10 Programmable IF -> THEN automation rules per colony
    public class MagicAutomationRule : IExposable
    {
        public string id;
        public string conditionLabel; // AllyBleeding | RangedClose | FireInside | LowMana | UnarmedFoe
        public string actionLabel;    // Heal | Disarm | Rain | DrinkPotion | OfferSurrender
        public bool enabled = true;

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", "");
            Scribe_Values.Look(ref conditionLabel, "cond", "");
            Scribe_Values.Look(ref actionLabel, "act", "");
            Scribe_Values.Look(ref enabled, "enabled", true);
        }
    }

    // #11 Weekly Council Marshal case file
    public class MarshalContract : IExposable
    {
        public string id;
        public string title;
        public string kind; // CaptureAlive | SeizeArtefact | Reconcile | RaidLab
        public int rewardSilver = 600;
        public bool completed;

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", "");
            Scribe_Values.Look(ref title, "title", "");
            Scribe_Values.Look(ref kind, "kind", "CaptureAlive");
            Scribe_Values.Look(ref rewardSilver, "rewardSilver", 600);
            Scribe_Values.Look(ref completed, "completed", false);
        }
    }

    // #3 Clan Named Hybrid Technique (Spellforge bridge)
    public class ClanTechnique : IExposable
    {
        public string name;
        public string schoolA;
        public string schoolB;
        public int mastery;

        public void ExposeData()
        {
            Scribe_Values.Look(ref name, "name", "");
            Scribe_Values.Look(ref schoolA, "schoolA", "Restraint");
            Scribe_Values.Look(ref schoolB, "schoolB", "Mirage");
            Scribe_Values.Look(ref mastery, "mastery", 1);
        }
    }

    // #6 Odyssey grav-ship crew roles
    public enum OdysseyCrewRole : byte { None = 0, Navigator = 1, GravEngineer = 2, LifeAlchemist = 3, WardenCommissar = 4 }

    /// <summary>
    /// V6.0 Master World State covering ALL 11 grand systems:
    ///  1. 4-Order Mana Economy (Academy / Inquisition / Syndicate / AntiMagic)
    ///  2. Prison Labor Redemption & Siphon Shackle Energy Redirect
    ///  3. Clan Named Techniques (Spellforge bridge)
    ///  4. Academy Semesters & Graduation
    ///  5. Anchored Permanent Domains
    ///  6. Odyssey Crew Roles
    ///  7. 16-School Familiar Evolution (Spark -> Companion -> Guardian)
    ///  8. 7-Monolith Archaeology Mystery
    ///  9. Living Chronicler Storyteller Logic
    /// 10. Programmable IF -> THEN AI Automation Rules
    /// 11. Council Marshal Weekly Case Board
    /// </summary>
    public class GameComponent_ConcordanceV6 : GameComponent
    {
        public static GameComponent_ConcordanceV6 Self => Current.Game?.GetComponent<GameComponent_ConcordanceV6>();

        // #1 4 Great Orders influence (0..100)
        public float orderAcademy = 40f;
        public float orderInquisition = 35f;
        public float orderSyndicate = 20f;
        public float orderAntiMagic = 25f;

        // #2 Prison Labor redemption progress per prisoner pawnID (0..100)
        private Dictionary<int, float> redemption = new Dictionary<int, float>();
        // #3 Clan named hybrid techniques
        public List<ClanTechnique> clanTechniques = new List<ClanTechnique>();
        // #4 Academy semester XP per student pawnID (0..100)
        private Dictionary<int, float> academyProgress = new Dictionary<int, float>();
        public int graduatesCount = 0;
        // #6 Odyssey crew role per pawnID
        private Dictionary<int, int> crewRoles = new Dictionary<int, int>();
        // #7 Familiar evolution stage per pawnID (1..3)
        private Dictionary<int, int> familiarTier = new Dictionary<int, int>();
        // #8 7 Ancient Monoliths discovered (0..7) & final choice (0=undecided, 1=Council, 2=Keep, 3=ShareAll)
        public int monolithsFound = 0;
        public int monolithChoice = 0;
        // #10 IF -> THEN AI rules
        public List<MagicAutomationRule> aiRules = new List<MagicAutomationRule>();
        // #11 Marshal Board contracts
        public List<MarshalContract> marshalContracts = new List<MarshalContract>();

        private int periodicTick;

        public GameComponent_ConcordanceV6(Game game)
        {
            EnsureDefaults();
        }

        private void EnsureDefaults()
        {
            if (aiRules == null || aiRules.Count == 0)
            {
                aiRules = new List<MagicAutomationRule>
                {
                    new MagicAutomationRule { id = "r1", conditionLabel = "AllyBleeding", actionLabel = "Heal", enabled = true },
                    new MagicAutomationRule { id = "r2", conditionLabel = "RangedClose", actionLabel = "Disarm", enabled = true },
                    new MagicAutomationRule { id = "r3", conditionLabel = "FireInside", actionLabel = "Rain", enabled = true },
                    new MagicAutomationRule { id = "r4", conditionLabel = "LowMana", actionLabel = "DrinkPotion", enabled = true },
                    new MagicAutomationRule { id = "r5", conditionLabel = "UnarmedFoe", actionLabel = "OfferSurrender", enabled = true },
                };
            }
            if (marshalContracts == null || marshalContracts.Count == 0)
            {
                RefreshMarshalBoard();
            }
            if (clanTechniques == null) clanTechniques = new List<ClanTechnique>();
        }

        public void RefreshMarshalBoard()
        {
            marshalContracts = new List<MarshalContract>
            {
                new MarshalContract { id = "m1", title = "Поймать беглеца живым", kind = "CaptureAlive", rewardSilver = 650 },
                new MarshalContract { id = "m2", title = "Изъять запретный гримуар", kind = "SeizeArtefact", rewardSilver = 520 },
                new MarshalContract { id = "m3", title = "Помирить спорящие школы", kind = "Reconcile", rewardSilver = 480 },
                new MarshalContract { id = "m4", title = "Прикрыть/спасти подпольную лабу", kind = "RaidLab", rewardSilver = 900 },
            };
        }

        public float GetRedemption(Pawn p) => p != null && redemption.TryGetValue(p.thingIDNumber, out float v) ? v : 0f;
        public void AddRedemption(Pawn p, float delta)
        {
            if (p == null) return;
            float val = Mathf.Clamp(GetRedemption(p) + delta, 0f, 100f);
            redemption[p.thingIDNumber] = val;
            if (val >= 100f && p.IsPrisonerOfColony)
            {
                redemption.Remove(p.thingIDNumber);
                Faction prevFaction = p.Faction;
                p.SetFaction(Faction.OfPlayer);
                p.guest?.SetGuestStatus(null);
                if (prevFaction != null && !prevFaction.IsPlayer) GameComponent_Concordance.Self?.AdjustWordRep(prevFaction, 12f);
                GameComponent_ConcordanceV4.Self?.AddLog($"{p.LabelShortCap} полностью искупил вину (Prison Labor) и добровольно вступил в колонию!");
                Messages.Message("MOC_Msg_PrisonerRedeemed".Translate(p.LabelShortCap), p, MessageTypeDefOf.PositiveEvent, true);
            }
        }

        public float GetAcademyProgress(Pawn p) => p != null && academyProgress.TryGetValue(p.thingIDNumber, out float v) ? v : 0f;
        public void AddAcademyProgress(Pawn p, float delta)
        {
            if (p == null) return;
            float val = Mathf.Clamp(GetAcademyProgress(p) + delta, 0f, 100f);
            academyProgress[p.thingIDNumber] = val;
            if (val >= 100f)
            {
                academyProgress[p.thingIDNumber] = 0f;
                graduatesCount++;
                AwakeningAndControlUtil.GrantBonusSpellPoints(p, 2);
                AwakeningAndControlUtil.LegalizeCore(p, 0.35f);
                GameComponent_ConcordanceV4.Self?.AddLog($"Выпускник Академии #{graduatesCount}: {p.LabelShortCap} получил диплом, лицензию и +2 очка чар!");
                Messages.Message("MOC_Msg_Graduated".Translate(p.LabelShortCap), p, MessageTypeDefOf.PositiveEvent, true);
            }
        }

        public OdysseyCrewRole GetCrewRole(Pawn p) => p != null && crewRoles.TryGetValue(p.thingIDNumber, out int v) ? (OdysseyCrewRole)v : OdysseyCrewRole.None;
        public void SetCrewRole(Pawn p, OdysseyCrewRole r) { if (p != null) crewRoles[p.thingIDNumber] = (int)r; }

        public int GetFamiliarTier(Pawn p) => p != null && familiarTier.TryGetValue(p.thingIDNumber, out int v) ? v : 1;
        public void EvolveFamiliar(Pawn p)
        {
            if (p == null) return;
            int t = Mathf.Min(3, GetFamiliarTier(p) + 1);
            familiarTier[p.thingIDNumber] = t;
            GameComponent_ConcordanceV4.Self?.AddLog($"Фамильяр {p.LabelShortCap} вырос до ступени {t}/3!");
        }

        public void CompleteMarshalContract(MarshalContract c, bool shadyBetray)
        {
            if (c == null || c.completed) return;
            c.completed = true;
            int pay = shadyBetray ? Mathf.RoundToInt(c.rewardSilver * 1.65f) : c.rewardSilver;
            if (Find.CurrentMap != null)
            {
                Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
                sil.stackCount = pay;
                DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(Find.CurrentMap), Find.CurrentMap, new[] { sil }, 90, false, false, false);
            }
            if (shadyBetray)
            {
                orderSyndicate = Mathf.Clamp(orderSyndicate + 8f, 0f, 100f);
                Pawn scapegoat = Find.CurrentMap?.mapPawns?.FreeColonistsSpawned?.FirstOrDefault();
                if (scapegoat != null) GameComponent_Notoriety.Raise(scapegoat, 0.5f, "Syndicate betrayal");
                GameComponent_ConcordanceV4.Self?.AddLog($"Дело «{c.title}» тайно продано Чёрному Синдикату (+{pay} сер., +0.5 зв.).");
            }
            else
            {
                orderAcademy = Mathf.Clamp(orderAcademy + 6f, 0f, 100f);
                AwakeningAndControlUtil.ReduceCouncilHeat(0.35f, "Marshal contract");
                GameComponent_ConcordanceV4.Self?.AddLog($"Дело Пристава «{c.title}» честно выполнено (+{pay} сер., -0.35 зв.).");
            }
        }

        public override void GameComponentTick()
        {
            periodicTick++;
            if (periodicTick < 2500) return; // roughly once per game hour
            periodicTick = 0;
            EnsureDefaults();

            var v4 = GameComponent_ConcordanceV4.Self;
            // #9 Living Chronicler reacts to actual player playstyle!
            if (v4 != null)
            {
                if (v4.capturedAliveCount > v4.enemiesKilledCount + 2)
                    orderAcademy = Mathf.Clamp(orderAcademy + 0.4f, 0f, 100f);
                if (v4.freeCityDeclared)
                    orderSyndicate = Mathf.Clamp(orderSyndicate + 0.35f, 0f, 100f);
                if ((GameComponent_Notoriety.Self?.Stars ?? 0f) >= 2.0f)
                    orderInquisition = Mathf.Clamp(orderInquisition + 0.5f, 0f, 100f);
            }

            // #2 Prison Labor redemption tick & #4 Academy student progress
            foreach (Map map in Find.Maps)
            {
                if (!map.IsPlayerHome) continue;
                foreach (Pawn pr in map.mapPawns.PrisonersOfColonySpawned)
                {
                    if (pr.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_CaptureMark) == true)
                        AddRedemption(pr, ConcordanceAddonHooksV5.PrisonLaborActive ? 2.4f : 1.0f);
                }
                ThingDef desk = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_AcademyRosterDesk");
                bool hasAcademy = desk != null && map.listerThings.ThingsOfDef(desk).Count > 0;
                if (hasAcademy)
                {
                    foreach (Pawn c in map.mapPawns.FreeColonistsSpawned.Where(x => x.ageTracker.AgeBiologicalYears <= 22))
                        AddAcademyProgress(c, 1.5f);
                }
            }
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref orderAcademy, "orderAcademy", 40f);
            Scribe_Values.Look(ref orderInquisition, "orderInquisition", 35f);
            Scribe_Values.Look(ref orderSyndicate, "orderSyndicate", 20f);
            Scribe_Values.Look(ref orderAntiMagic, "orderAntiMagic", 25f);
            Scribe_Values.Look(ref graduatesCount, "graduatesCount", 0);
            Scribe_Values.Look(ref monolithsFound, "monolithsFound", 0);
            Scribe_Values.Look(ref monolithChoice, "monolithChoice", 0);

            Scribe_Collections.Look(ref redemption, "redemption", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref clanTechniques, "clanTechniques", LookMode.Deep);
            Scribe_Collections.Look(ref academyProgress, "academyProgress", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref crewRoles, "crewRoles", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref familiarTier, "familiarTier", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref aiRules, "aiRules", LookMode.Deep);
            Scribe_Collections.Look(ref marshalContracts, "marshalContracts", LookMode.Deep);

            if (redemption == null) redemption = new Dictionary<int, float>();
            if (clanTechniques == null) clanTechniques = new List<ClanTechnique>();
            if (academyProgress == null) academyProgress = new Dictionary<int, float>();
            if (crewRoles == null) crewRoles = new Dictionary<int, int>();
            if (familiarTier == null) familiarTier = new Dictionary<int, int>();
            if (aiRules == null) aiRules = new List<MagicAutomationRule>();
            if (marshalContracts == null) marshalContracts = new List<MarshalContract>();
        }
    }

    // =========================================================================
    // #2 Siphon Shackle Post (Prison Labor: siphons captive mana -> nearby allies)
    // =========================================================================

    public class CompProperties_SiphonShacklePost : CompProperties
    {
        public float radius = 8f;
        public CompProperties_SiphonShacklePost() => compClass = typeof(CompSiphonShacklePost);
    }

    public class CompSiphonShacklePost : ThingComp
    {
        private CompProperties_SiphonShacklePost Props => (CompProperties_SiphonShacklePost)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            float pool = 0f;
            foreach (Pawn pr in parent.Map.mapPawns.PrisonersOfColonySpawned)
            {
                if (pr.Position.DistanceTo(parent.Position) > Props.radius) continue;
                CompManaCast mc = pr.TryGetComp<CompManaCast>();
                if (mc != null && mc.Mana >= 8f && mc.TrySpend(6f)) pool += 6f;
                GameComponent_ConcordanceV6.Self?.AddRedemption(pr, 0.4f);
            }
            if (pool > 0f)
            {
                Pawn ally = parent.Map.mapPawns.FreeColonistsSpawned.FirstOrDefault(a =>
                    a.Position.DistanceTo(parent.Position) <= 14f && a.TryGetComp<CompManaCast>() is CompManaCast am && am.Mana < am.MaxMana * 0.9f);
                if (ally != null)
                {
                    CompManaCast am = ally.TryGetComp<CompManaCast>();
                    am.SetMana(Mathf.Min(am.MaxMana, am.Mana + pool));
                }
            }
        }
    }

    // =========================================================================
    // #5 Anchored Permanent Domain Building (powers colony aura & draws rivals)
    // =========================================================================

    public class CompProperties_DomainAnchor : CompProperties
    {
        public float radius = 16f;
        public CompProperties_DomainAnchor() => compClass = typeof(CompDomainAnchor);
    }

    public class CompDomainAnchor : ThingComp
    {
        private CompProperties_DomainAnchor Props => (CompProperties_DomainAnchor)props;
        public string schoolKey = "Sanctum";

        public override void PostExposeData() => Scribe_Values.Look(ref schoolKey, "schoolKey", "Sanctum");

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            GameComponent_ConcordanceV4.Self?.CleanseCorruption(parent.Map, parent.Position, Props.radius);
            foreach (Pawn a in parent.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(parent.Position) <= Props.radius))
            {
                AwakeningAndControlUtil.AddTimedHediff(a, ConcordanceDefOf.MOC_SerenityAura, 40f, 1f);
                CompManaCast mc = a.TryGetComp<CompManaCast>();
                if (mc != null) mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + 4f));
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = $"Якорь: {schoolKey}",
                defaultDesc = "Сменить стихию постоянного Домена колонии.",
                icon = TexCommand.DesirePower,
                action = () =>
                {
                    var all = ConcordanceAffinities.All;
                    int idx = Array.FindIndex(all, s => s.Key == schoolKey);
                    schoolKey = all[(idx + 1) % all.Length].Key;
                }
            };
        }
    }

    // =========================================================================
    // #8 Ancient Concordance Monolith (click to excavate 1/7 pieces of lore!)
    // =========================================================================

    public class CompProperties_AncientMonolith : CompProperties
    {
        public CompProperties_AncientMonolith() => compClass = typeof(CompAncientMonolith);
    }

    public class CompAncientMonolith : ThingComp
    {
        private bool excavated;
        public override void PostExposeData() => Scribe_Values.Look(ref excavated, "excavated", false);

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            if (excavated) yield break;
            yield return new Command_Action
            {
                defaultLabel = "Изучить древний монолит",
                defaultDesc = "Открывает часть забытой эпохи Конкорданса (1 из 7).",
                icon = TexCommand.Install,
                action = () =>
                {
                    excavated = true;
                    var v6 = GameComponent_ConcordanceV6.Self;
                    if (v6 != null)
                    {
                        v6.monolithsFound = Mathf.Min(7, v6.monolithsFound + 1);
                        GameComponent_ConcordanceV4.Self?.AddLog($"Изучен древний монолит ({v6.monolithsFound}/7)!");
                        Messages.Message("MOC_Msg_MonolithFound".Translate(v6.monolithsFound), parent, MessageTypeDefOf.PositiveEvent, true);
                    }
                }
            };
        }
    }
}
