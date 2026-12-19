using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ManaOdyssey;
using ManaOdyssey.Core;
using ManaOdyssey.Council;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ManaOdysseyConcordance
{
    public enum WorldEpoch : byte { Abundance = 0, Suspicion = 1, RiftAge = 2, Renaissance = 3 }
    public enum PrisonerTemperament : byte { Docile = 0, Agitator = 1, Informant = 2 }

    /// <summary>Safe cross-version reflection helpers for RimWorld 1.6 / 1.7 internals.</summary>
    internal static class V7Reflect
    {
        private static FieldInfo f_WornByCorpse;
        private static MethodInfo m_SetWornByCorpse;
        private static bool initCorpse;

        private static MethodInfo m_GetProject;
        private static FieldInfo f_CurrentProj;
        private static MethodInfo m_AddProgress;
        private static MethodInfo m_ResearchPerformed;
        private static bool initResearch;

        public static void ClearTainted(Apparel a)
        {
            if (a == null) return;
            if (!initCorpse)
            {
                initCorpse = true;
                f_WornByCorpse = AccessTools.Field(typeof(Apparel), "wornByCorpseInt");
                m_SetWornByCorpse = AccessTools.PropertySetter(typeof(Apparel), "WornByCorpse");
            }
            try
            {
                if (m_SetWornByCorpse != null) m_SetWornByCorpse.Invoke(a, new object[] { false });
                else if (f_WornByCorpse != null) f_WornByCorpse.SetValue(a, false);
            }
            catch { }
        }

        public static void BoostCurrentResearch(float amount, Pawn researcher = null)
        {
            if (Find.ResearchManager == null || amount <= 0f) return;
            if (!initResearch)
            {
                initResearch = true;
                m_GetProject = AccessTools.Method(typeof(ResearchManager), "GetProject", new[] { typeof(KnowledgeCategoryDef) })
                            ?? AccessTools.Method(typeof(ResearchManager), "GetProject", Type.EmptyTypes);
                f_CurrentProj = AccessTools.Field(typeof(ResearchManager), "currentProj");
                m_AddProgress = AccessTools.Method(typeof(ResearchManager), "AddProgress", new[] { typeof(ResearchProjectDef), typeof(float), typeof(Pawn) });
                m_ResearchPerformed = AccessTools.Method(typeof(ResearchManager), "ResearchPerformed", new[] { typeof(float), typeof(Pawn) });
            }
            try
            {
                ResearchProjectDef proj = null;
                if (m_GetProject != null)
                {
                    proj = (m_GetProject.GetParameters().Length == 0
                        ? m_GetProject.Invoke(Find.ResearchManager, null)
                        : m_GetProject.Invoke(Find.ResearchManager, new object[] { null })) as ResearchProjectDef;
                }
                if (proj == null && f_CurrentProj != null)
                    proj = f_CurrentProj.GetValue(Find.ResearchManager) as ResearchProjectDef;

                if (proj != null && m_AddProgress != null)
                    m_AddProgress.Invoke(Find.ResearchManager, new object[] { proj, amount, researcher });
                else if (m_ResearchPerformed != null && researcher != null)
                    m_ResearchPerformed.Invoke(Find.ResearchManager, new object[] { amount, researcher });
            }
            catch { }
        }

        public static IEnumerable<Pawn> GetDirectChildren(Pawn parent)
        {
            if (parent?.relations == null) yield break;
            foreach (DirectPawnRelation rel in parent.relations.DirectRelations)
            {
                if (rel?.otherPawn != null && rel.def == PawnRelationDefOf.Child && !rel.otherPawn.Dead)
                    yield return rel.otherPawn;
            }
        }
    }

    /// <summary>
    /// V7.0 FINAL Master Engine implementing all selected features from Lists 1–4:
    ///   - Quiet Alarm evacuation, Auto-Mentor teaching, Favorite Spell memory, Dynamic Titles, One-click Rune Repair
    ///   - House Emblem / Motto / Color
    ///   - World Epochs (Abundance / Suspicion / RiftAge / Renaissance) with active modifiers
    ///   - Colony Charter Laws (4 laws with active buffs, smuggling, redemption &amp; execution reactions)
    ///   - Annual Election (auto every 60 days + manual), Amnesty Day, Rumors, Archmage Bluff, World Gazette
    ///   - Prisoner Temperament (Prison Labor: Docile / Agitator / Informant stash reveal)
    ///   - Guest Assassination (live-capture reward), Trader Intern (10-day helper + tuition payout)
    ///   - Mid-Battle Truce Offer, Enemy Loot-and-Retreat, Faction Defeat Counter-Memory, Siege Staging Camp
    ///   - Sky City Academy visits, Rebel Uprising sides/squads, Colony Crystal Core (5 eras), Archive snapshots
    ///   - Evolving School Tradition bonus, Biotech Dynasty Inheritance, Underground Vault rooms &amp; Frozen Scholars
    /// </summary>
    public class GameComponent_ConcordanceV7 : GameComponent
    {
        public static GameComponent_ConcordanceV7 Self => Current.Game?.GetComponent<GameComponent_ConcordanceV7>();

        // Colony Identity & House Emblem
        public string houseName = "Дом Конкорданса";
        public string houseMotto = "Сила в мере, мир в слове";
        public int houseColorIndex = 0; // 0=Teal, 1=Gold, 2=Indigo, 3=Crimson, 4=Emerald

        // Quiet Alarm & Auto-Mentor
        public bool quietAlarmActive = false;
        public int designatedMentorId = -1;

        // Colony Charter Laws (4 laws with real reactions)
        public bool lawNoExecutions = true;
        public bool lawWeaponPermits = false;
        public bool lawNightContraband = false;
        public bool lawEqualUnderLaw = true;

        // World Epoch & Politics
        public WorldEpoch currentEpoch = WorldEpoch.Abundance;
        public int nextEpochTick = 1800000; // ~30 days
        public int electedLeaderId = -1;
        public int lastElectionDay = -1;
        public int lastAmnestyDay = -99;
        public bool archmageBluffActive = false;
        public float globalRumors = 0f; // -100 feared/bloody .. +100 honored/merciful
        public string lastGazette = "На планете спокойно — цены на кристаллы стабильны.";

        // Active live events & choices
        public bool rebelUprisingActive = false;
        public int skyCityVisitUntilTick = -1;
        public bool truceOfferActive = false;
        public int truceFactionId = -1;
        public bool siegeCampActive = false;
        public int siegeFactionId = -1;
        public int activeAssassinId = -1;
        public int activeVipGuestId = -1;
        public int activeVipFactionId = -1;
        public int activeInternId = -1;
        public int internExpiryTick = -1;

        // Colony Crystal Core level (1..5), School Tradition & Archive snapshots
        public int crystalCoreLevel = 1;
        private Dictionary<string, int> schoolUsage = new Dictionary<string, int>();
        public string dominantTradition = "Restraint";
        public List<string> archiveSnapshots = new List<string>();

        // Per-pawn / per-faction tracking
        private Dictionary<int, string> favSpellDisplay = new Dictionary<int, string>();
        private Dictionary<string, int> spellTally = new Dictionary<string, int>();
        private Dictionary<int, string> pawnTitle = new Dictionary<int, string>();
        private Dictionary<int, int> prisonerTemp = new Dictionary<int, int>();
        private HashSet<int> informantPaidIds = new HashSet<int>();
        private Dictionary<int, int> factionLosses = new Dictionary<int, int>();
        private HashSet<int> spawnedPlaceOfPowerMaps = new HashSet<int>();

        public int vaultDepth = 0;
        private int periodicTick;
        private int lastTruceAlertTick = -999999;

        public GameComponent_ConcordanceV7(Game game) { }

        public Color HouseColor
        {
            get
            {
                switch (houseColorIndex)
                {
                    case 1: return new Color(0.95f, 0.78f, 0.35f);
                    case 2: return new Color(0.49f, 0.65f, 1.00f);
                    case 3: return new Color(0.85f, 0.25f, 0.42f);
                    case 4: return new Color(0.45f, 0.82f, 0.35f);
                    default: return new Color(0.37f, 0.76f, 0.72f);
                }
            }
        }

        public bool SkyCityOverhead => Find.TickManager != null && Find.TickManager.TicksGame <= skyCityVisitUntilTick;

        public void RecordSpellUse(Pawn p, SpellDef sp)
        {
            if (p == null || sp == null) return;
            string k = $"{p.thingIDNumber}:{sp.defName}";
            int n = (spellTally.TryGetValue(k, out int c) ? c : 0) + 1;
            spellTally[k] = n;
            favSpellDisplay[p.thingIDNumber] = $"{sp.label} ({n})";

            // Track colony school tradition (#12)
            if (!string.IsNullOrEmpty(sp.affinity))
            {
                int sc = (schoolUsage.TryGetValue(sp.affinity, out int s) ? s : 0) + 1;
                schoolUsage[sp.affinity] = sc;
                var top = schoolUsage.OrderByDescending(x => x.Value).FirstOrDefault();
                if (!string.IsNullOrEmpty(top.Key) && top.Key != dominantTradition)
                {
                    dominantTradition = top.Key;
                    GameComponent_ConcordanceV4.Self?.AddLog($"Традиция Дома сместилась к школе «{dominantTradition}»!");
                }
            }

            // Dynamic Mage Titles (#40)
            if (n == 10 && sp.affinity == "Weather") SetTitle(p, "Укротитель Пламени");
            else if (n == 10 && sp.affinity == "Restraint") SetTitle(p, "Белый Конвоир");
            else if (n == 10 && sp.affinity == "Mirage") SetTitle(p, "Мастер Зеркал");
            else if (n == 10 && sp.affinity == "Dream") SetTitle(p, "Хранитель Сна");
            else if (n == 10 && sp.affinity == "Magnetism") SetTitle(p, "Рельсовый Страж");
            else if (n == 10 && sp.affinity == "Steam") SetTitle(p, "Мастер Пара");
            else if (n == 10 && sp.affinity == "Ink") SetTitle(p, "Владыка Печати");
            else if (n == 10 && sp.affinity == "Alchemy") SetTitle(p, "Мастер Настоя");
            else if (n == 10 && sp.affinity == "Sanctum") SetTitle(p, "Хранитель Тишины");
            else if (n == 15) SetTitle(p, "Железное Ядро");
        }

        public string GetFavoriteSpell(Pawn p) => p != null && favSpellDisplay.TryGetValue(p.thingIDNumber, out string s) ? s : "—";
        public string GetTitle(Pawn p) => p != null && pawnTitle.TryGetValue(p.thingIDNumber, out string s) ? s : "";

        public void SetTitle(Pawn p, string t)
        {
            if (p == null || string.IsNullOrEmpty(t)) return;
            if (!pawnTitle.TryGetValue(p.thingIDNumber, out string prev) || prev != t)
            {
                pawnTitle[p.thingIDNumber] = t;
                GameComponent_ConcordanceV4.Self?.AddLog($"{p.LabelShortCap} заслужил титул «{t}»!");
                Messages.Message("MOC_Msg_TitleEarned".Translate(p.LabelShortCap, t), p, MessageTypeDefOf.PositiveEvent, false);
            }
        }

        public PrisonerTemperament GetTemperament(Pawn pr)
        {
            if (pr == null) return PrisonerTemperament.Docile;
            if (!prisonerTemp.TryGetValue(pr.thingIDNumber, out int v))
            {
                v = Rand.Range(0, 3);
                prisonerTemp[pr.thingIDNumber] = v;
            }
            return (PrisonerTemperament)v;
        }

        public void RecordFactionDefeat(Faction f)
        {
            if (f == null || f.IsPlayer) return;
            int id = f.loadID;
            factionLosses[id] = (factionLosses.TryGetValue(id, out int c) ? c : 0) + 1;
        }

        public int GetFactionLosses(Faction f) => f != null && factionLosses.TryGetValue(f.loadID, out int c) ? c : 0;

        public void ToggleQuietAlarm(Map map)
        {
            quietAlarmActive = !quietAlarmActive;
            if (map == null) return;
            if (quietAlarmActive)
            {
                IntVec3 safe = FindSafeHall(map);
                foreach (Pawn p in map.mapPawns.FreeColonistsSpawned)
                {
                    bool nonCombatant = p.ageTracker.AgeBiologicalYears < 14
                        || p.WorkTagIsDisabled(WorkTags.Violent)
                        || (p.skills?.GetSkill(SkillDefOf.Medicine)?.Level ?? 0) >= 8;
                    if (nonCombatant && !p.Downed && p.CurJobDef != JobDefOf.Goto)
                        p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, safe), JobTag.Escaping);
                }
                foreach (Pawn pr in map.mapPawns.PrisonersOfColonySpawned)
                {
                    if (!pr.Downed && pr.CurJobDef != JobDefOf.Goto)
                        pr.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, safe), JobTag.Escaping);
                }
                Messages.Message("MOC_Msg_QuietAlarmOn".Translate(), MessageTypeDefOf.NeutralEvent, true);
                GameComponent_ConcordanceV4.Self?.AddLog("Активирована Тихая тревога: дети, врачи и пленные уходят в безопасный зал.");
            }
            else
            {
                Messages.Message("MOC_Msg_QuietAlarmOff".Translate(), MessageTypeDefOf.NeutralEvent, false);
            }
        }

        public void RepairAllDefenses(Map map)
        {
            if (map == null) return;
            int fixedCount = 0;
            foreach (string dn in new[] { "MOC_ContourNode", "MOC_MirrorFacet", "MOC_DomainAnchor", "MOC_AntiMagic_Suppressor", "MOC_SiphonShacklePost", "MOC_TrueSightLantern" })
            {
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(dn);
                if (td == null) continue;
                foreach (Thing t in map.listerThings.ThingsOfDef(td))
                {
                    if (t.HitPoints < t.MaxHitPoints) { t.HitPoints = t.MaxHitPoints; fixedCount++; }
                }
            }
            Messages.Message("MOC_Msg_RepairedDefenses".Translate(fixedCount), MessageTypeDefOf.PositiveEvent, false);
            GameComponent_ConcordanceV4.Self?.AddLog($"Восстановлено узлов обороны и зеркал: {fixedCount}.");
        }

        public void HoldAnnualElection(Map map)
        {
            if (map == null) return;
            Pawn best = map.mapPawns.FreeColonistsSpawned
                .Where(p => !p.Dead && p.RaceProps.Humanlike)
                .OrderByDescending(p => (p.skills?.GetSkill(SkillDefOf.Social)?.Level ?? 0) + (GameComponent_ConcordanceV4.Self?.GetKarma(p) ?? 0) / 5)
                .FirstOrDefault();
            if (best == null) return;
            electedLeaderId = best.thingIDNumber;
            lastElectionDay = GenDate.DaysPassed;
            SetTitle(best, "Глава Конкорданса");
            if (ConcordanceDefOf.MOC_SerenityAura != null)
                AwakeningAndControlUtil.AddTimedHediff(best, ConcordanceDefOf.MOC_SerenityAura, 120f, 1f);
            GameComponent_ConcordanceV4.Self?.AddLog($"Ежегодные выборы: главой колонии избран {best.LabelShortCap}!");
            Messages.Message("MOC_Msg_LeaderElected".Translate(best.LabelShortCap), best, MessageTypeDefOf.PositiveEvent, true);
        }

        public void DeclareAmnestyDay(Map map)
        {
            int today = GenDate.DaysPassed;
            if (today - lastAmnestyDay < 30) { Messages.Message("MOC_Msg_AmnestyCooldown".Translate(), MessageTypeDefOf.RejectInput, false); return; }
            lastAmnestyDay = today;
            globalRumors = Mathf.Clamp(globalRumors + 15f, -100f, 100f);
            AwakeningAndControlUtil.ReduceCouncilHeat(0.8f, "Amnesty day");
            if (map != null)
            {
                foreach (Pawn c in map.mapPawns.FreeColonistsSpawned)
                {
                    if (ConcordanceDefOf.MOC_Thought_Serenity != null)
                        c.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
                    ClearNegativeMemories(c, 2);
                }
                foreach (Pawn pr in map.mapPawns.PrisonersOfColonySpawned)
                    GameComponent_ConcordanceV6.Self?.AddRedemption(pr, 35f);
            }
            Faction ally = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => !f.IsPlayer && !f.HostileTo(Faction.OfPlayer) && !f.def.hidden);
            ally?.TryAffectGoodwillWith(Faction.OfPlayer, 10, false, false);
            GameComponent_ConcordanceV4.Self?.AddLog("Проведён День Амнистии: рост доверия, −0.8 зв., +35% искупления пленных, +10 к отношениям!");
            Messages.Message("MOC_Msg_AmnestyDone".Translate(), MessageTypeDefOf.PositiveEvent, true);
        }

        public void CycleEpoch()
        {
            currentEpoch = (WorldEpoch)(((int)currentEpoch + 1) % 4);
            nextEpochTick = Find.TickManager.TicksGame + 1800000;
            string[] names = { "Эпоха Изобилия", "Эпоха Подозрения", "Эпоха Разломов", "Эпоха Возрождения" };
            lastGazette = $"Смена эпохи! Наступила {names[(int)currentEpoch]}.";
            GameComponent_ConcordanceV4.Self?.AddLog(lastGazette);
            Messages.Message(lastGazette, MessageTypeDefOf.NeutralEvent, true);
        }

        public void RefreshGazette()
        {
            string[] headlines =
            {
                "На востоке заметили Небесный город Академии — цены на свитки выросли.",
                "Племя антимагии перекрыло караванную тропу у старых руин.",
                "После бури разломов в предгорьях нашли редкие кристаллы Сна и Астрала.",
                "Совет Магов обсуждает амнистию для отклонённых веток.",
                "Торговцы ищут алхимические антидоты и очищенные ампулы.",
                $"Ходят слухи о {houseName}: репутация {globalRumors:+0;-0;0}."
            };
            lastGazette = headlines[Rand.Range(0, headlines.Length)];
            GameComponent_ConcordanceV4.Self?.AddLog($"Газета мира: {lastGazette}");
        }

        // === Active Event Decisions ===

        private static void RaiseCouncilHeatSafe(float amount, string reason)
        {
            if (amount <= 0f) return;
            Pawn who = Find.Maps?.SelectMany(m => m.mapPawns.FreeColonistsSpawned).FirstOrDefault(p => !p.Dead);
            if (who != null)
            {
                try { GameComponent_Notoriety.Raise(who, amount, reason ?? "Concordance"); } catch { }
            }
        }

        public void ResolveRebelUprising(bool sideWithCouncil, Map map)
        {
            if (!rebelUprisingActive) return;
            rebelUprisingActive = false;
            if (sideWithCouncil)
            {
                AwakeningAndControlUtil.ReduceCouncilHeat(1.0f, "Loyal in uprising");
                globalRumors = Mathf.Clamp(globalRumors + 8f, -100f, 100f);
                if (map != null && CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, CellFinder.EdgeRoadChance_Hostile, out IntVec3 cell))
                {
                    Faction enemy = Find.FactionManager.FirstFactionOfDef(FactionDefOf.Pirate) ?? Find.FactionManager.RandomEnemyFaction();
                    PawnKindDef pk = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Gunner") ?? PawnKindDefOf.Colonist;
                    for (int i = 0; i < 2; i++)
                    {
                        Pawn reb = PawnGenerator.GeneratePawn(pk, enemy);
                        GenSpawn.Spawn(reb, cell, map);
                        AwakeningAndControlUtil.IllegalAwaken(reb, 2, 0f, 0f, false, false, "Rift", null, 0f, "rebel");
                    }
                }
                GameComponent_ConcordanceV4.Self?.AddLog("Вы встали на сторону Совета! −1.0 зв., мятежные маги атакуют периметр.");
            }
            else
            {
                if (GameComponent_ConcordanceV4.Self != null) GameComponent_ConcordanceV4.Self.houseReputation += 15f;
                globalRumors = Mathf.Clamp(globalRumors + 10f, -100f, 100f);
                RaiseCouncilHeatSafe(0.55f, "Backed rebels");
                if (map != null && CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, CellFinder.EdgeRoadChance_Friendly, out IntVec3 cell))
                {
                    Pawn ally = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                    GenSpawn.Spawn(ally, cell, map);
                    AwakeningAndControlUtil.IllegalAwaken(ally, 3, 0f, 0f, false, false, "Restraint", null, 0f, "rebel_ally");
                    SetTitle(ally, "Свободный Маг");
                    GameComponent_ConcordanceV4.Self?.AddLog($"Вы поддержали мятеж! Присоединился свободный маг {ally.LabelShortCap} (+15 Репутации слова).");
                }
            }
        }

        public void TradeWithSkyCity(Map map)
        {
            if (map == null || !SkyCityOverhead) return;
            Thing crys = map.listerThings.ThingsOfDef(ConcordanceDefOf.MO_ManaCrystal).FirstOrDefault(t => t.stackCount >= 3);
            if (crys == null) { Messages.Message("Для обмена с Небесным Городом нужно 3 кристалла маны.", MessageTypeDefOf.RejectInput, false); return; }
            crys.SplitOff(3).Destroy();
            ThingDef scrollDef = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ManaScroll_Single") ?? ConcordanceDefOf.MO_ManaCrystal;
            Thing scroll = ThingMaker.MakeThing(scrollDef);
            scroll.stackCount = 2;
            Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
            sil.stackCount = 240;
            DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, new[] { scroll, sil }, 90, false, false, false);
            foreach (Pawn c in map.mapPawns.FreeColonistsSpawned.Where(x => x.TryGetComp<CompManaCore>()?.IsMage == true))
                GameComponent_ConcordanceV6.Self?.AddAcademyProgress(c, 15f);
            skyCityVisitUntilTick = -1;
            GameComponent_ConcordanceV4.Self?.AddLog("Небесный Город Академии обменял 3 кристалла на 2 свитка, 240 серебра и +15% к обучению!");
        }

        public void AcceptTruceOffer(Map map)
        {
            if (!truceOfferActive || map == null) return;
            truceOfferActive = false;
            int evacuated = 0;
            foreach (Pawn foe in map.mapPawns.AllPawnsSpawned.Where(x => x.HostileTo(Faction.OfPlayer) && !x.Dead && !x.Downed).ToList())
            {
                if (CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, CellFinder.EdgeRoadChance_Hostile, out IntVec3 edge))
                    foe.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Flee, edge), JobCondition.InterruptForced);
                evacuated++;
            }
            Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
            sil.stackCount = 180 + evacuated * 45;
            DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, new[] { sil }, 90, false, false, false);
            globalRumors = Mathf.Clamp(globalRumors + 10f, -100f, 100f);
            if (GameComponent_ConcordanceV4.Self != null) GameComponent_ConcordanceV4.Self.houseReputation += 6f;
            GameComponent_ConcordanceV4.Self?.AddLog($"Принято перемирие посреди боя! Враг отступил, выкуп: {sil.stackCount} серебра.");
        }

        public void StealSiegeSupplies(Map map)
        {
            if (!siegeCampActive || map == null) return;
            siegeCampActive = false;
            if (Rand.Chance(0.65f))
            {
                Thing crys = ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal);
                crys.stackCount = Rand.Range(4, 8);
                Thing stl = ThingMaker.MakeThing(ThingDefOf.Steel);
                stl.stackCount = 120;
                DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, new[] { crys, stl }, 80, false, false, false);
                GameComponent_ConcordanceV4.Self?.AddLog($"Ночная вылазка удалась! Выкрадено {crys.stackCount} крист. и 120 стали из осадного лагеря.");
            }
            else
            {
                globalRumors = Mathf.Clamp(globalRumors - 5f, -100f, 100f);
                if (CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, CellFinder.EdgeRoadChance_Hostile, out IntVec3 cell))
                {
                    Faction enemy = Find.FactionManager.FirstFactionOfDef(FactionDefOf.Pirate) ?? Find.FactionManager.RandomEnemyFaction();
                    PawnKindDef pk = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Gunner") ?? PawnKindDefOf.Colonist;
                    Pawn scout = PawnGenerator.GeneratePawn(pk, enemy);
                    GenSpawn.Spawn(scout, cell, map);
                }
                GameComponent_ConcordanceV4.Self?.AddLog("Дозор заметил вылазку — осадный лагерь свернулся, оставив одного лазутчика.");
            }
        }

        public void NegotiateSiege(Map map)
        {
            if (!siegeCampActive || map == null) return;
            siegeCampActive = false;
            if (globalRumors >= 15f)
            {
                globalRumors = Mathf.Clamp(globalRumors + 4f, -100f, 100f);
                GameComponent_ConcordanceV4.Self?.AddLog("Авторитет Дома подействовал: осадный лагерь ушёл без боя и без платы!");
                return;
            }
            Thing sil = map.listerThings.ThingsOfDef(ThingDefOf.Silver).FirstOrDefault(t => t.stackCount >= 180);
            if (sil != null)
            {
                sil.SplitOff(180).Destroy();
                globalRumors = Mathf.Clamp(globalRumors + 5f, -100f, 100f);
                GameComponent_ConcordanceV4.Self?.AddLog("Переговоры удались: уплачено 180 серебра, осада отменена.");
            }
            else
            {
                siegeCampActive = true;
                Messages.Message("Для откупа нужно 180 серебра (или слухи +15).", MessageTypeDefOf.RejectInput, false);
            }
        }

        public void RecordArchiveSnapshot(Map map)
        {
            string leader = map?.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.thingIDNumber == electedLeaderId)?.LabelShortCap ?? "Совет";
            string snap = $"День {GenDate.DaysPassed}: {currentEpoch}, традиция {dominantTradition}, глава {leader}, Ядро {crystalCoreLevel}/5";
            archiveSnapshots.Add(snap);
            if (archiveSnapshots.Count > 24) archiveSnapshots.RemoveAt(0);
            V7Reflect.BoostCurrentResearch(120f);
            GameComponent_ConcordanceV4.Self?.AddLog($"Архив записал летопись эпохи: {snap} (+120 иссл.).");
        }

        public void GrantArchiveWisdom(Map map)
        {
            if (map == null || archiveSnapshots.Count == 0) { Messages.Message("Сначала запишите хотя бы одну летопись эпохи.", MessageTypeDefOf.RejectInput, false); return; }
            foreach (Pawn c in map.mapPawns.FreeColonistsSpawned.Where(p => p.ageTracker.AgeBiologicalYears <= 25))
            {
                c.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(350f, true);
                GameComponent_ConcordanceV6.Self?.AddAcademyProgress(c, 8f);
            }
            GameComponent_ConcordanceV4.Self?.AddLog($"Молодые маги изучили {archiveSnapshots.Count} записей Архива (+350 опыта интеллекта).");
        }

        // === Hooks called from HarmonyPatches ===

        public void HandleDynastyInheritance(Pawn dead)
        {
            if (dead == null || dead.Map == null || !dead.IsColonist) return;
            CompManaCore deadCore = dead.TryGetComp<CompManaCore>();
            if (deadCore == null || !deadCore.IsMage) return;

            Pawn heir = V7Reflect.GetDirectChildren(dead).FirstOrDefault(c => c.Map == dead.Map)
                ?? dead.Map.mapPawns.FreeColonistsSpawned.FirstOrDefault(c => c != dead && !c.Dead && c.ageTracker.AgeBiologicalYears <= 22);
            if (heir == null) return;

            heir.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(800f, true);
            CompManaCore heirCore = heir.TryGetComp<CompManaCore>();
            if (heirCore != null && heirCore.IsMage) AwakeningAndControlUtil.GrantBonusSpellPoints(heirCore, 1);
            string inheritedTitle = GetTitle(dead);
            if (!string.IsNullOrEmpty(inheritedTitle)) SetTitle(heir, $"Наследник ({inheritedTitle})");
            if (ConcordanceDefOf.MOC_Thought_Serenity != null)
                heir.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
            GameComponent_ConcordanceV4.Self?.AddLog($"Наследие династии: {dead.LabelShortCap} передал знания магии и семейную реликвию {heir.LabelShortCap}!");
        }

        public void OnCaptiveExecuted(Pawn victim)
        {
            if (victim == null || !victim.IsPrisonerOfColony) return;
            if (lawNoExecutions)
            {
                globalRumors = Mathf.Clamp(globalRumors - 18f, -100f, 100f);
                if (GameComponent_ConcordanceV4.Self != null) GameComponent_ConcordanceV4.Self.houseReputation -= 10f;
                GameComponent_ConcordanceV4.Self?.AddLog("Нарушен Устав «Без казней»! Репутация и слухи резко упали.");
            }
        }

        public static void ClearNegativeMemories(Pawn p, int maxToRemove)
        {
            var list = p?.needs?.mood?.thoughts?.memories?.Memories;
            if (list == null) return;
            int removed = 0;
            for (int i = list.Count - 1; i >= 0 && removed < maxToRemove; i--)
            {
                if (list[i].MoodOffset() < -1f)
                {
                    p.needs.mood.thoughts.memories.RemoveMemory(list[i]);
                    removed++;
                }
            }
        }

        public IntVec3 FindSafeHall(Map map)
        {
            foreach (string dn in new[] { "MOC_TruceTemple", "MOC_OathAltar", "MOC_DomainAnchor" })
            {
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(dn);
                Thing b = td != null ? map.listerThings.ThingsOfDef(td).FirstOrDefault() : null;
                if (b != null) return b.Position;
            }
            return map.Center;
        }

        public override void GameComponentTick()
        {
            periodicTick++;
            if (periodicTick < 2500) return;
            periodicTick = 0;

            int now = Find.TickManager.TicksGame;
            if (now >= nextEpochTick) CycleEpoch();

            // Annual election auto-fire every 60 days (#29)
            int day = GenDate.DaysPassed;
            if (lastElectionDay < 0) lastElectionDay = day;
            if (day - lastElectionDay >= 60)
            {
                Map home = Find.Maps.FirstOrDefault(m => m.IsPlayerHome);
                if (home != null) HoldAnnualElection(home);
            }

            // Rumor drift from captured vs killed ratio (#9)
            var v4 = GameComponent_ConcordanceV4.Self;
            if (v4 != null)
            {
                if (v4.capturedAliveCount > v4.enemiesKilledCount) globalRumors = Mathf.Clamp(globalRumors + 0.5f, -100f, 100f);
                else if (v4.enemiesKilledCount > v4.capturedAliveCount + 4) globalRumors = Mathf.Clamp(globalRumors - 0.5f, -100f, 100f);
            }

            // World Epoch active modifiers (#11 List 4)
            if (currentEpoch == WorldEpoch.Abundance && (GameComponent_Notoriety.Self?.Stars ?? 0f) > 0.2f)
                AwakeningAndControlUtil.ReduceCouncilHeat(0.03f, null);
            else if (currentEpoch == WorldEpoch.Suspicion && (GameComponent_Notoriety.Self?.Stars ?? 0f) < 2.5f)
                RaiseCouncilHeatSafe(0.02f, "Epoch of Suspicion");

            // Charter Law passive effects (#28)
            if (lawWeaponPermits && (GameComponent_Notoriety.Self?.Stars ?? 0f) > 0.1f)
                AwakeningAndControlUtil.ReduceCouncilHeat(0.01f, null);
            if (lawNightContraband && (GameComponent_Notoriety.Self?.Stars ?? 0f) < 2.8f)
                RaiseCouncilHeatSafe(0.015f, "Night Contraband");

            foreach (Map map in Find.Maps)
            {
                if (!map.IsPlayerHome) continue;

                // One-time natural Place of Power spawn on player home map (#20)
                if (!spawnedPlaceOfPowerMaps.Contains(map.uniqueID))
                {
                    spawnedPlaceOfPowerMaps.Add(map.uniqueID);
                    ThingDef pop = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_PlaceOfPower");
                    if (pop != null && !map.listerThings.ThingsOfDef(pop).Any())
                    {
                        if (CellFinder.TryFindRandomCellNear(map.Center, map, 22, c => c.Standable(map) && !c.Fogged(map) && c.GetEdifice(map) == null, out IntVec3 cell))
                        {
                            Thing t = GenSpawn.Spawn(ThingMaker.MakeThing(pop), cell, map);
                            t.SetFaction(Faction.OfPlayer);
                            v4?.AddLog("Разведчики обнаружили древнее Место Силы неподалёку от базы!");
                        }
                    }
                }

                // Night Contraband payout (#28)
                int hr = GenLocalDate.HourInteger(map);
                if (lawNightContraband && (hr == 1 || hr == 2) && Rand.Chance(0.18f))
                {
                    Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
                    sil.stackCount = Rand.Range(25, 55);
                    DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, new[] { sil }, 60, false, false, false);
                    v4?.AddLog($"Ночная контрабанда принесла +{sil.stackCount} серебра.");
                }

                // RiftAge occasional wild crystal (#11 List 4)
                if (currentEpoch == WorldEpoch.RiftAge && Rand.Chance(0.03f))
                {
                    if (CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, 0.5f, out IntVec3 edge))
                    {
                        Thing c = ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal);
                        c.stackCount = Rand.Range(1, 3);
                        GenPlace.TryPlaceThing(c, edge, map, ThingPlaceMode.Near);
                    }
                }

                // Colonist bonuses: Epoch, Auto-Mentor (#35), Charter Equal Law (#28), Tradition (#12)
                Pawn mentor = designatedMentorId >= 0 ? map.mapPawns.FreeColonistsSpawned.FirstOrDefault(x => x.thingIDNumber == designatedMentorId) : null;
                foreach (Pawn c in map.mapPawns.FreeColonistsSpawned)
                {
                    if (currentEpoch == WorldEpoch.Abundance || currentEpoch == WorldEpoch.RiftAge)
                    {
                        CompManaCast mc = c.TryGetComp<CompManaCast>();
                        if (mc != null) mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + (currentEpoch == WorldEpoch.RiftAge ? 4f : 2f)));
                    }
                    if (currentEpoch == WorldEpoch.Renaissance && c.ageTracker.AgeBiologicalYears <= 28)
                    {
                        c.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(110f, true);
                        GameComponent_ConcordanceV6.Self?.AddAcademyProgress(c, 1.5f);
                    }
                    if (mentor != null && c != mentor && c.ageTracker.AgeBiologicalYears <= 22)
                    {
                        c.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(80f, true);
                        GameComponent_ConcordanceV6.Self?.AddAcademyProgress(c, 1.2f);
                    }
                    if (lawEqualUnderLaw && Rand.Chance(0.15f) && ConcordanceDefOf.MOC_Thought_Serenity != null)
                        c.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);

                    ApplyTraditionBonus(c, map);
                }

                // Prisoner Temperament (#14 List 3) & Equal Law bonus
                foreach (Pawn pr in map.mapPawns.PrisonersOfColonySpawned)
                {
                    if (lawEqualUnderLaw) GameComponent_ConcordanceV6.Self?.AddRedemption(pr, 1.5f);
                    PrisonerTemperament temp = GetTemperament(pr);
                    if (temp == PrisonerTemperament.Agitator)
                    {
                        // Agitator reduces nearby prisoners' redemption slightly unless near SiphonShacklePost
                        ThingDef sh = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_SiphonShacklePost");
                        bool shackled = sh != null && map.listerThings.ThingsOfDef(sh).Any(s => s.Position.DistanceTo(pr.Position) <= 6f);
                        if (!shackled)
                            GameComponent_ConcordanceV6.Self?.AddRedemption(pr, -1.2f);
                    }
                    else if (temp == PrisonerTemperament.Informant && !informantPaidIds.Contains(pr.thingIDNumber))
                    {
                        float red = GameComponent_ConcordanceV6.Self?.GetRedemption(pr) ?? 0f;
                        if (red >= 35f)
                        {
                            informantPaidIds.Add(pr.thingIDNumber);
                            Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
                            sil.stackCount = Rand.Range(160, 260);
                            Thing crys = ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal);
                            crys.stackCount = Rand.Range(2, 4);
                            DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, new[] { sil, crys }, 80, false, false, false);
                            v4?.AddLog($"Пленный-информатор {pr.LabelShortCap} сдал тайник банды: +{sil.stackCount} сер., +{crys.stackCount} крист.!");
                        }
                    }
                }

                // #16 Guest Assassination live-capture reward check
                if (activeAssassinId >= 0)
                {
                    Pawn assassin = map.mapPawns.AllPawnsSpawned.FirstOrDefault(p => p.thingIDNumber == activeAssassinId);
                    if (assassin != null && !assassin.Dead && (assassin.Downed || assassin.IsPrisonerOfColony))
                    {
                        activeAssassinId = -1;
                        Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
                        sil.stackCount = 450;
                        DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, new[] { sil }, 90, false, false, false);
                        Faction vipFac = Find.FactionManager.AllFactions.FirstOrDefault(f => f.loadID == activeVipFactionId);
                        vipFac?.TryAffectGoodwillWith(Faction.OfPlayer, 18, false, false);
                        if (v4 != null) v4.houseReputation += 10f;
                        v4?.AddLog("Наёмный убийца взят живым! Фракция гостя заплатила 450 серебра и +18 к отношениям.");
                        Messages.Message("Убийца гостя пойман живым! Награда: 450 серебра.", assassin, MessageTypeDefOf.PositiveEvent, true);
                    }
                }

                // #17 Trader Intern 10-day graduation & tuition payout
                if (activeInternId >= 0 && now >= internExpiryTick)
                {
                    Pawn intern = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.thingIDNumber == activeInternId);
                    activeInternId = -1;
                    Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
                    sil.stackCount = 300;
                    Thing crys = ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal);
                    crys.stackCount = 2;
                    DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, new[] { sil, crys }, 80, false, false, false);
                    v4?.AddLog("Стажёр торговцев завершил 10-дневное обучение и выплатил 300 сер. + 2 крист.!");
                    if (intern != null && !intern.Dead)
                        intern.ExitMap(false, Rot4.South);
                }

                // #24 Mid-Battle Truce Offer & #25 Enemy Loot-and-Retreat
                var hostiles = map.mapPawns.AllPawnsSpawned.Where(x => x.HostileTo(Faction.OfPlayer) && !x.Dead).ToList();
                if (hostiles.Count > 0)
                {
                    int downed = hostiles.Count(x => x.Downed);
                    if (!truceOfferActive && downed >= 2 && hostiles.Any(x => !x.Downed) && now - lastTruceAlertTick > 40000)
                    {
                        truceOfferActive = true;
                        truceFactionId = hostiles[0].Faction?.loadID ?? -1;
                        lastTruceAlertTick = now;
                        v4?.AddLog("Враг просит о перемирии посреди боя (выкуп за отход)! Решение во вкладке V7.");
                        Messages.Message("Враг предлагает перемирие и выкуп — откройте вкладку V7!", MessageTypeDefOf.NeutralEvent, true);
                    }

                    // #25 Raiders grab nearby loose mana crystals and flee when hurt
                    foreach (Pawn foe in hostiles.Where(x => !x.Downed && x.health.summaryHealth.SummaryHealthPercent < 0.72f && x.CurJobDef != JobDefOf.Flee))
                    {
                        Thing loot = GenRadial.RadialDistinctThingsAround(foe.Position, map, 3.5f, true)
                            .FirstOrDefault(t => t.def == ConcordanceDefOf.MO_ManaCrystal && t.Spawned);
                        if (loot != null && CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, CellFinder.EdgeRoadChance_Hostile, out IntVec3 edge))
                        {
                            Thing grabbed = loot.SplitOff(Mathf.Min(2, loot.stackCount));
                            foe.inventory?.innerContainer?.TryAdd(grabbed);
                            foe.jobs.StartJob(JobMaker.MakeJob(JobDefOf.Flee, edge), JobCondition.InterruptOptional);
                            v4?.AddLog($"{foe.LabelShortCap} схватил {grabbed.stackCount} крист. маны и отступает!");
                        }
                    }
                }
                else
                {
                    truceOfferActive = false;
                }
            }
        }

        private void ApplyTraditionBonus(Pawn c, Map map)
        {
            switch (dominantTradition)
            {
                case "Alchemy":
                    Hediff tox = c.health?.hediffSet?.GetFirstHediffOfDef(HediffDefOf.ToxicBuildup);
                    if (tox != null) tox.Severity = Mathf.Max(0f, tox.Severity - 0.04f);
                    break;
                case "Chronicle":
                case "Ink":
                    c.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(35f, true);
                    break;
                case "Bastion":
                case "Oath":
                    HediffDef sw = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_SwornShield");
                    if (sw != null && !c.health.hediffSet.HasHediff(sw) && Rand.Chance(0.10f))
                        AwakeningAndControlUtil.AddTimedHediff(c, sw, 45f, 1f);
                    break;
                case "Dream":
                case "Sanctum":
                    if (Rand.Chance(0.12f) && ConcordanceDefOf.MOC_Thought_Serenity != null)
                        c.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
                    break;
                case "Steam":
                case "Weather":
                    Fire f = GenRadial.RadialDistinctThingsAround(c.Position, map, 4f, true).OfType<Fire>().FirstOrDefault();
                    if (f != null && Rand.Chance(0.25f)) f.fireSize = Mathf.Max(0.1f, f.fireSize - 0.35f);
                    break;
                case "Restraint":
                    if (c.IsColonist && Rand.Chance(0.12f))
                    {
                        Pawn pr = map.mapPawns.PrisonersOfColonySpawned.FirstOrDefault();
                        if (pr != null) GameComponent_ConcordanceV6.Self?.AddRedemption(pr, 0.8f);
                    }
                    break;
            }
        }

        public override void ExposeData()
        {
            Scribe_Values.Look(ref houseName, "houseName", "Дом Конкорданса");
            Scribe_Values.Look(ref houseMotto, "houseMotto", "Сила в мере, мир в слове");
            Scribe_Values.Look(ref houseColorIndex, "houseColorIndex", 0);
            Scribe_Values.Look(ref quietAlarmActive, "quietAlarmActive", false);
            Scribe_Values.Look(ref designatedMentorId, "designatedMentorId", -1);
            Scribe_Values.Look(ref lawNoExecutions, "lawNoExecutions", true);
            Scribe_Values.Look(ref lawWeaponPermits, "lawWeaponPermits", false);
            Scribe_Values.Look(ref lawNightContraband, "lawNightContraband", false);
            Scribe_Values.Look(ref lawEqualUnderLaw, "lawEqualUnderLaw", true);
            Scribe_Values.Look(ref electedLeaderId, "electedLeaderId", -1);
            Scribe_Values.Look(ref lastElectionDay, "lastElectionDay", -1);
            Scribe_Values.Look(ref lastAmnestyDay, "lastAmnestyDay", -99);
            Scribe_Values.Look(ref archmageBluffActive, "archmageBluffActive", false);
            Scribe_Values.Look(ref globalRumors, "globalRumors", 0f);
            Scribe_Values.Look(ref lastGazette, "lastGazette", "");
            Scribe_Values.Look(ref rebelUprisingActive, "rebelUprisingActive", false);
            Scribe_Values.Look(ref skyCityVisitUntilTick, "skyCityVisitUntilTick", -1);
            Scribe_Values.Look(ref truceOfferActive, "truceOfferActive", false);
            Scribe_Values.Look(ref truceFactionId, "truceFactionId", -1);
            Scribe_Values.Look(ref siegeCampActive, "siegeCampActive", false);
            Scribe_Values.Look(ref siegeFactionId, "siegeFactionId", -1);
            Scribe_Values.Look(ref activeAssassinId, "activeAssassinId", -1);
            Scribe_Values.Look(ref activeVipGuestId, "activeVipGuestId", -1);
            Scribe_Values.Look(ref activeVipFactionId, "activeVipFactionId", -1);
            Scribe_Values.Look(ref activeInternId, "activeInternId", -1);
            Scribe_Values.Look(ref internExpiryTick, "internExpiryTick", -1);
            Scribe_Values.Look(ref crystalCoreLevel, "crystalCoreLevel", 1);
            Scribe_Values.Look(ref dominantTradition, "dominantTradition", "Restraint");
            Scribe_Values.Look(ref vaultDepth, "vaultDepth", 0);
            Scribe_Values.Look(ref nextEpochTick, "nextEpochTick", 1800000);
            Scribe_Values.Look(ref lastTruceAlertTick, "lastTruceAlertTick", -999999);

            int ep = (int)currentEpoch;
            Scribe_Values.Look(ref ep, "currentEpoch", 0);
            currentEpoch = (WorldEpoch)Mathf.Clamp(ep, 0, 3);

            Scribe_Collections.Look(ref archiveSnapshots, "archiveSnapshots", LookMode.Value);
            Scribe_Collections.Look(ref schoolUsage, "schoolUsage", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref favSpellDisplay, "favSpellDisplay", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref spellTally, "spellTally", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref pawnTitle, "pawnTitle", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref prisonerTemp, "prisonerTemp", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref informantPaidIds, "informantPaidIds", LookMode.Value);
            Scribe_Collections.Look(ref factionLosses, "factionLosses", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref spawnedPlaceOfPowerMaps, "spawnedPlaceOfPowerMaps", LookMode.Value);

            if (archiveSnapshots == null) archiveSnapshots = new List<string>();
            if (schoolUsage == null) schoolUsage = new Dictionary<string, int>();
            if (favSpellDisplay == null) favSpellDisplay = new Dictionary<int, string>();
            if (spellTally == null) spellTally = new Dictionary<string, int>();
            if (pawnTitle == null) pawnTitle = new Dictionary<int, string>();
            if (prisonerTemp == null) prisonerTemp = new Dictionary<int, int>();
            if (informantPaidIds == null) informantPaidIds = new HashSet<int>();
            if (factionLosses == null) factionLosses = new Dictionary<int, int>();
            if (spawnedPlaceOfPowerMaps == null) spawnedPlaceOfPowerMaps = new HashSet<int>();
        }
    }

    // =========================================================================
    // V7 Furniture, Megaprojects & Item Comps
    // =========================================================================

    public class CompProperties_ColonyCrystalCore : CompProperties
    {
        public CompProperties_ColonyCrystalCore() => compClass = typeof(CompColonyCrystalCore);
    }

    public class CompColonyCrystalCore : ThingComp
    {
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            int lvl = GameComponent_ConcordanceV7.Self?.crystalCoreLevel ?? 1;
            float rad = 10f + lvl * 4f;
            foreach (Pawn c in parent.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(parent.Position) <= rad))
            {
                CompManaCast mc = c.TryGetComp<CompManaCast>();
                if (mc != null) mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + 3f * lvl));
                if (lvl >= 3 && ConcordanceDefOf.MOC_SerenityAura != null && !c.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_SerenityAura))
                    AwakeningAndControlUtil.AddTimedHediff(c, ConcordanceDefOf.MOC_SerenityAura, 40f, 1f);
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            var v7 = GameComponent_ConcordanceV7.Self;
            if (v7 == null) yield break;
            int lvl = v7.crystalCoreLevel;
            if (lvl >= 5) yield break;
            yield return new Command_Action
            {
                defaultLabel = $"Улучшить Ядро ({lvl} -> {lvl + 1})",
                defaultDesc = $"Требуется {lvl * 3} кристаллов маны на карте.",
                icon = TexCommand.DesirePower,
                action = () =>
                {
                    int req = lvl * 3;
                    Thing crys = parent.Map?.listerThings.ThingsOfDef(ConcordanceDefOf.MO_ManaCrystal).FirstOrDefault(t => t.stackCount >= req);
                    if (crys == null) { Messages.Message($"Нужно {req} кристаллов маны.", parent, MessageTypeDefOf.RejectInput); return; }
                    crys.SplitOff(req).Destroy();
                    v7.crystalCoreLevel = lvl + 1;
                    GameComponent_ConcordanceV4.Self?.AddLog($"Кристальное Ядро Колонии улучшено до эпохи {v7.crystalCoreLevel}/5!");
                }
            };
        }
    }

    public class CompProperties_SereneBedExtra : CompProperties
    {
        public CompProperties_SereneBedExtra() => compClass = typeof(CompSereneBedExtra);
    }

    public class CompSereneBedExtra : ThingComp
    {
        public override void CompTickRare()
        {
            if (!parent.Spawned || !(parent is Building_Bed bed)) return;
            foreach (Pawn p in bed.CurOccupants)
            {
                if (p == null || p.Dead) continue;
                GameComponent_ConcordanceV7.ClearNegativeMemories(p, 1);
                if (ConcordanceDefOf.MOC_Thought_Serenity != null)
                    p.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
            }
        }
    }

    public class CompProperties_StasisPreserver : CompProperties
    {
        public float radius = 3.5f;
        public CompProperties_StasisPreserver() => compClass = typeof(CompStasisPreserver);
    }

    public class CompStasisPreserver : ThingComp
    {
        private CompProperties_StasisPreserver Props => (CompProperties_StasisPreserver)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, Props.radius, true))
            {
                CompRottable rot = t.TryGetComp<CompRottable>();
                if (rot != null) rot.RotProgress = 0f;
            }
        }
    }

    public class CompProperties_QuietDryCabinet : CompProperties
    {
        public float radius = 5f;
        public CompProperties_QuietDryCabinet() => compClass = typeof(CompQuietDryCabinet);
    }

    public class CompQuietDryCabinet : ThingComp
    {
        private CompProperties_QuietDryCabinet Props => (CompProperties_QuietDryCabinet)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            // Clean blood & dirt nearby
            foreach (Filth fl in GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, Props.radius, true).OfType<Filth>().ToList())
                fl.Destroy();
            // Mend & remove deadman/tainted flag on worn apparel
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(parent.Position) <= Props.radius))
            {
                if (p.apparel?.WornApparel == null) continue;
                foreach (Apparel a in p.apparel.WornApparel)
                {
                    if (a.HitPoints < a.MaxHitPoints) a.HitPoints = Mathf.Min(a.MaxHitPoints, a.HitPoints + 4);
                    V7Reflect.ClearTainted(a);
                }
            }
        }
    }

    public class CompProperties_MoodChandelier : CompProperties
    {
        public float radius = 8f;
        public CompProperties_MoodChandelier() => compClass = typeof(CompMoodChandelier);
    }

    public class CompMoodChandelier : ThingComp
    {
        private CompProperties_MoodChandelier Props => (CompProperties_MoodChandelier)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            var nearby = parent.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(parent.Position) <= Props.radius).ToList();
            if (nearby.Count == 0) return;
            float avgMood = nearby.Average(p => p.needs?.mood?.CurLevelPercentage ?? 0.6f);
            foreach (Pawn p in nearby)
            {
                if (ConcordanceDefOf.MOC_SerenityAura != null && !p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_SerenityAura))
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_SerenityAura, 40f, 1f);
                if (avgMood < 0.45f && ConcordanceDefOf.MOC_Thought_Serenity != null)
                    p.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
            }
        }
    }

    public class CompProperties_StaffRechargeRack : CompProperties
    {
        public float radius = 6f;
        public CompProperties_StaffRechargeRack() => compClass = typeof(CompStaffRechargeRack);
    }

    public class CompStaffRechargeRack : ThingComp
    {
        private CompProperties_StaffRechargeRack Props => (CompProperties_StaffRechargeRack)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            // Repair nearby loose staffs/weapons
            foreach (Thing w in GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, Props.radius, true))
            {
                if (w.def.IsWeapon && w.def.defName.Contains("Staff") && w.HitPoints < w.MaxHitPoints)
                    w.HitPoints = Mathf.Min(w.MaxHitPoints, w.HitPoints + 3);
            }
            // Restore mana to passing mages (extra if carrying a staff)
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(parent.Position) <= Props.radius))
            {
                CompManaCast mc = p.TryGetComp<CompManaCast>();
                if (mc == null) continue;
                bool hasStaff = p.equipment?.Primary?.def?.defName?.Contains("Staff") == true;
                mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + (hasStaff ? 12f : 6f)));
                if (hasStaff && p.equipment.Primary.HitPoints < p.equipment.Primary.MaxHitPoints)
                    p.equipment.Primary.HitPoints = Mathf.Min(p.equipment.Primary.MaxHitPoints, p.equipment.Primary.HitPoints + 2);
            }
        }
    }

    public class CompProperties_MentorPairChair : CompProperties
    {
        public float radius = 5f;
        public CompProperties_MentorPairChair() => compClass = typeof(CompMentorPairChair);
    }

    public class CompMentorPairChair : ThingComp
    {
        private CompProperties_MentorPairChair Props => (CompProperties_MentorPairChair)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            var near = parent.Map.mapPawns.FreeColonistsSpawned.Where(x => !x.Downed && x.Position.DistanceTo(parent.Position) <= Props.radius).ToList();
            if (near.Count < 2) return;
            Pawn mentor = near.OrderByDescending(p => p.ageTracker.AgeBiologicalYears + (p.skills?.GetSkill(SkillDefOf.Intellectual)?.Level ?? 0)).First();
            SkillRecord bestSkill = mentor.skills?.skills?.OrderByDescending(s => s.Level).FirstOrDefault();
            foreach (Pawn pupil in near.Where(p => p != mentor))
            {
                // x3 teaching transfer when seated/paired together!
                pupil.skills?.GetSkill(bestSkill?.def ?? SkillDefOf.Intellectual)?.Learn(210f, true);
                GameComponent_ConcordanceV6.Self?.AddAcademyProgress(pupil, 3.6f);
            }
        }
    }

    public class CompProperties_ResonatorBookshelf : CompProperties
    {
        public float radius = 6f;
        public CompProperties_ResonatorBookshelf() => compClass = typeof(CompResonatorBookshelf);
    }

    public class CompResonatorBookshelf : ThingComp
    {
        private CompProperties_ResonatorBookshelf Props => (CompProperties_ResonatorBookshelf)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            int books = GenRadial.RadialDistinctThingsAround(parent.Position, parent.Map, Props.radius, true)
                .Count(t => t.def.defName.Contains("Grimoire") || t.def.defName.Contains("Scroll") || t.def.defName.Contains("Tome"));
            Pawn scholar = parent.Map.mapPawns.FreeColonistsSpawned.FirstOrDefault(p => p.Position.DistanceTo(parent.Position) <= Props.radius);
            if (scholar != null)
            {
                float mult = 1f + Mathf.Min(books, 4) * 0.5f;
                scholar.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(60f * mult, true);
                if (books > 0) V7Reflect.BoostCurrentResearch(14f * mult, scholar);
            }
        }
    }

    public class CompProperties_AlchemyBath : CompProperties
    {
        public float radius = 4f;
        public CompProperties_AlchemyBath() => compClass = typeof(CompAlchemyBath);
    }

    public class CompAlchemyBath : ThingComp
    {
        private CompProperties_AlchemyBath Props => (CompProperties_AlchemyBath)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(parent.Position) <= Props.radius))
            {
                Hediff tox = p.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.ToxicBuildup);
                if (tox != null) tox.Severity = Mathf.Max(0f, tox.Severity - 0.15f);
                p.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault()?.Heal(4f);
            }
        }
    }

    public class CompProperties_ArchiveOfAllTime : CompProperties
    {
        public CompProperties_ArchiveOfAllTime() => compClass = typeof(CompArchiveOfAllTime);
    }

    public class CompArchiveOfAllTime : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            var v7 = GameComponent_ConcordanceV7.Self;
            if (v7 == null) yield break;
            yield return new Command_Action
            {
                defaultLabel = $"Записать эпоху ({v7.archiveSnapshots.Count})",
                defaultDesc = "Сохраняет снимок знаний колонии и ускоряет текущее исследование (+120).",
                icon = TexCommand.DesirePower,
                action = () => v7.RecordArchiveSnapshot(parent.Map)
            };
            yield return new Command_Action
            {
                defaultLabel = "Обучить по Архиву",
                defaultDesc = "Передаёт накопленные записи молодым магам колонии.",
                icon = TexCommand.GatherSpotActive,
                action = () => v7.GrantArchiveWisdom(parent.Map)
            };
        }
    }

    public class CompProperties_TruceTemple : CompProperties
    {
        public CompProperties_TruceTemple() => compClass = typeof(CompTruceTemple);
    }

    public class CompTruceTemple : ThingComp
    {
        private int cd;
        public override void PostExposeData() => Scribe_Values.Look(ref cd, "cd", 0);
        public override void CompTickRare() { if (cd > 0) cd--; }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = cd > 0 ? $"Храм отдыхает ({cd})" : "Обряд перемирия",
                defaultDesc = "Снимает нервный срыв у колонистов рядом и укрепляет репутацию Дома.",
                icon = TexCommand.GatherSpotActive,
                action = () =>
                {
                    if (cd > 0 || parent.Map == null) return;
                    cd = 360;
                    foreach (Pawn c in parent.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(parent.Position) <= 16f))
                    {
                        if (c.InMentalState) c.mindState?.mentalStateHandler?.CurState?.RecoverFromState();
                        GameComponent_ConcordanceV7.ClearNegativeMemories(c, 2);
                        if (ConcordanceDefOf.MOC_Thought_Serenity != null)
                            c.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
                    }
                    if (GameComponent_ConcordanceV7.Self != null)
                        GameComponent_ConcordanceV7.Self.globalRumors = Mathf.Clamp(GameComponent_ConcordanceV7.Self.globalRumors + 6f, -100f, 100f);
                    GameComponent_ConcordanceV4.Self?.AddLog("Проведён обряд перемирия в Храме: умы успокоены, слухи +6.");
                }
            };
        }
    }

    public class CompProperties_UndergroundVault : CompProperties
    {
        public CompProperties_UndergroundVault() => compClass = typeof(CompUndergroundVault);
    }

    public class CompUndergroundVault : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "Исследовать слой под базой",
                defaultDesc = "Вскрывает зал древних: тайник, ловушка, библиотека или замороженный учёный!",
                icon = TexCommand.Install,
                action = () =>
                {
                    var v7 = GameComponent_ConcordanceV7.Self;
                    if (v7 == null || parent.Map == null) return;
                    v7.vaultDepth++;
                    int roll = v7.vaultDepth % 4;
                    if (roll == 1)
                    {
                        Thing crys = ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal);
                        crys.stackCount = Rand.Range(4, 8);
                        GenPlace.TryPlaceThing(crys, parent.Position, parent.Map, ThingPlaceMode.Near);
                        GameComponent_ConcordanceV4.Self?.AddLog($"Подземный слой #{v7.vaultDepth}: кристальный тайник (+{crys.stackCount} крист.)!");
                    }
                    else if (roll == 2)
                    {
                        GasUtility.AddGas(parent.Position, parent.Map, GasType.BlindSmoke, 4f);
                        Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
                        sil.stackCount = 160;
                        GenPlace.TryPlaceThing(sil, parent.Position, parent.Map, ThingPlaceMode.Near);
                        GameComponent_ConcordanceV4.Self?.AddLog($"Подземный слой #{v7.vaultDepth}: сработала дымовая ловушка древних, но найдено 160 серебра!");
                    }
                    else if (roll == 3)
                    {
                        ThingDef scDef = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ManaScroll_Single") ?? ConcordanceDefOf.MO_ManaCrystal;
                        GenPlace.TryPlaceThing(ThingMaker.MakeThing(scDef), parent.Position, parent.Map, ThingPlaceMode.Near);
                        V7Reflect.BoostCurrentResearch(160f);
                        GameComponent_ConcordanceV4.Self?.AddLog($"Подземный слой #{v7.vaultDepth}: забытая библиотека (+свиток, +160 к исследованию)!");
                    }
                    else
                    {
                        Pawn scholar = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
                        GenSpawn.Spawn(scholar, parent.Position, parent.Map);
                        string[] affs = { "Chronicle", "Ink", "Steam", "Astral", "Dream", "Sanctum" };
                        AwakeningAndControlUtil.LegalAwaken(scholar, 3, 0f, 0f, affs[Rand.Range(0, affs.Length)], false, "frozen_scholar");
                        v7.SetTitle(scholar, "Древний Учёный");
                        GameComponent_ConcordanceV4.Self?.AddLog($"Подземный слой #{v7.vaultDepth}: пробуждён замороженный учёный {scholar.LabelShortCap}!");
                        Messages.Message($"Из глубины пробуждён учёный {scholar.LabelShortCap}!", scholar, MessageTypeDefOf.PositiveEvent, true);
                    }
                }
            };
        }
    }

    public class CompProperties_SkyLift : CompProperties
    {
        public CompProperties_SkyLift() => compClass = typeof(CompSkyLift);
    }

    public class CompSkyLift : ThingComp
    {
        private int timer;
        public override void PostExposeData() => Scribe_Values.Look(ref timer, "timer", 0);
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            timer++;
            if (timer >= 360)
            {
                timer = 0;
                ThingDef astral = DefDatabase<ThingDef>.GetNamedSilentFail("MO_ManaCrystal_Astral") ?? ConcordanceDefOf.MO_ManaCrystal;
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(astral), parent.Position, parent.Map, ThingPlaceMode.Near);
            }
        }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "Обмен с орбитой (150 сер.)",
                defaultDesc = "Отправляет 150 серебра по лифту и получает 2 астральных кристалла.",
                icon = TexCommand.DesirePower,
                action = () =>
                {
                    Thing sil = parent.Map?.listerThings.ThingsOfDef(ThingDefOf.Silver).FirstOrDefault(t => t.stackCount >= 150);
                    if (sil == null) { Messages.Message("Нужно 150 серебра на карте.", parent, MessageTypeDefOf.RejectInput); return; }
                    sil.SplitOff(150).Destroy();
                    ThingDef astral = DefDatabase<ThingDef>.GetNamedSilentFail("MO_ManaCrystal_Astral") ?? ConcordanceDefOf.MO_ManaCrystal;
                    Thing crys = ThingMaker.MakeThing(astral);
                    crys.stackCount = 2;
                    GenPlace.TryPlaceThing(crys, parent.Position, parent.Map, ThingPlaceMode.Near);
                    GameComponent_ConcordanceV4.Self?.AddLog("Небесный лифт доставил 2 астральных кристалла с орбиты!");
                }
            };
        }
    }

    public class CompProperties_GreatPeaceBeacon : CompProperties
    {
        public CompProperties_GreatPeaceBeacon() => compClass = typeof(CompGreatPeaceBeacon);
    }

    public class CompGreatPeaceBeacon : ThingComp
    {
        private int cd;
        public override void PostExposeData() => Scribe_Values.Look(ref cd, "cd", 0);
        public override void CompTickRare() { if (cd > 0) cd--; }

        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = cd > 0 ? $"Маяк перезаряжается ({cd})" : "Импульс мира",
                defaultDesc = "Снижает розыск, успокаивает врагов и дарит безмятежность колонии.",
                icon = TexCommand.GatherSpotActive,
                action = () =>
                {
                    if (cd > 0 || parent.Map == null) return;
                    cd = 720; // ~3 days
                    AwakeningAndControlUtil.ReduceCouncilHeat(0.65f, "Great Peace Beacon");
                    foreach (Pawn c in parent.Map.mapPawns.FreeColonistsSpawned)
                        if (ConcordanceDefOf.MOC_SerenityAura != null)
                            AwakeningAndControlUtil.AddTimedHediff(c, ConcordanceDefOf.MOC_SerenityAura, 120f, 1f);
                    foreach (Pawn f in parent.Map.mapPawns.AllPawnsSpawned.Where(x => x.HostileTo(Faction.OfPlayer)))
                        if (ConcordanceDefOf.MOC_SurrenderOffer != null)
                            f.health?.AddHediff(ConcordanceDefOf.MOC_SurrenderOffer);
                    GameComponent_ConcordanceV4.Self?.AddLog("Великий Маяк Покоя испустил волну перемирия!");
                }
            };
        }
    }

    public class CompProperties_ReprieveWatch : CompProperties_UseEffect
    {
        public CompProperties_ReprieveWatch() => compClass = typeof(CompUseEffect_ReprieveWatch);
    }

    public class CompUseEffect_ReprieveWatch : CompUseEffect
    {
        public override void DoEffect(Pawn user)
        {
            if (user == null) return;
            HediffDef coag = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_Coagulant");
            if (coag != null) AwakeningAndControlUtil.AddTimedHediff(user, coag, 120f, 1.5f);
            user.health?.hediffSet?.hediffs.OfType<Hediff_Injury>().FirstOrDefault()?.Heal(25f);
            Messages.Message("MOC_Msg_ReprieveUsed".Translate(user.LabelShortCap), user, MessageTypeDefOf.PositiveEvent, true);
        }
    }

    // === V7 Steam & Ink SpellEffects (FIXED signatures & fields!) ===
    public class SpellEffect_SteamPush : SpellEffect
    {
        public float radius = 5f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null) return;
            float r = radius > 0.1f ? radius : 5f;
            GasUtility.AddGas(moment.pos.ToIntVec3(), run.map, GasType.BlindSmoke, r);
            foreach (Pawn f in run.map.mapPawns.AllPawnsSpawned.Where(x => x.HostileTo(Faction.OfPlayer) && x.Position.DistanceTo(moment.pos.ToIntVec3()) <= r))
                if (ConcordanceDefOf.MOC_Dazzled != null)
                    AwakeningAndControlUtil.AddTimedHediff(f, ConcordanceDefOf.MOC_Dazzled, 18f, 1f);
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_InkSeal : SpellEffect
    {
        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn p = EffectUtil.HitThing(run, moment) as Pawn ?? run.caster;
            if (p == null) return;
            HediffDef tat = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_Tattoo_Ward");
            if (tat != null && !p.health.hediffSet.HasHediff(tat)) p.health.AddHediff(tat);
            CompManaCast mc = p.TryGetComp<CompManaCast>();
            if (mc != null) mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + 25f));
            p.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(300f, true);
            if (ConcordanceDefOf.MOC_Thought_Serenity != null)
                p.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
            if (run.spell?.tier == SpellTier.God && run.map != null)
            {
                ThingDef sc = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ManaScroll_Single");
                if (sc != null) GenPlace.TryPlaceThing(ThingMaker.MakeThing(sc), p.Position, run.map, ThingPlaceMode.Near);
            }
        }
    }

    // === V7 Living World Incidents ===
    public class IncidentWorker_SkyCityAcademy : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            var v7 = GameComponent_ConcordanceV7.Self;
            if (v7 != null) v7.skyCityVisitUntilTick = Find.TickManager.TicksGame + 120000; // 2 days overhead
            Thing scroll = ThingMaker.MakeThing(DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ManaScroll_Single") ?? ConcordanceDefOf.MO_ManaCrystal);
            scroll.stackCount = 1;
            DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, new[] { scroll }, 100, false, false, false);
            v7?.RefreshGazette();
            SendStandardLetter(parms, new TargetInfo(map.Center, map));
            return true;
        }
    }

    public class IncidentWorker_RebelUprising : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            var v7 = GameComponent_ConcordanceV7.Self;
            if (v7 == null) return false;
            v7.rebelUprisingActive = true;
            GameComponent_ConcordanceV4.Self?.AddLog("Началось восстание нелегальных магов! Выберите сторону во вкладке V7.");
            SendStandardLetter(parms, LookTargets.Invalid);
            return true;
        }
    }

    public class IncidentWorker_EpochShift : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            GameComponent_ConcordanceV7.Self?.CycleEpoch();
            SendStandardLetter(parms, LookTargets.Invalid);
            return true;
        }
    }

    public class IncidentWorker_WorldGazette : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            GameComponent_ConcordanceV7.Self?.RefreshGazette();
            SendStandardLetter(parms, LookTargets.Invalid);
            return true;
        }
    }

    public class IncidentWorker_GuestAssassination : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null || !CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, CellFinder.EdgeRoadChance_Hostile, out IntVec3 cell)) return false;
            Faction ally = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => !f.IsPlayer && !f.HostileTo(Faction.OfPlayer) && !f.def.hidden);
            if (ally != null && CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, CellFinder.EdgeRoadChance_Friendly, out IntVec3 gCell))
            {
                Pawn vip = PawnGenerator.GeneratePawn(DefDatabase<PawnKindDef>.GetNamedSilentFail("Town_Trader") ?? PawnKindDefOf.Colonist, ally);
                GenSpawn.Spawn(vip, gCell, map);
                if (GameComponent_ConcordanceV7.Self != null)
                {
                    GameComponent_ConcordanceV7.Self.activeVipGuestId = vip.thingIDNumber;
                    GameComponent_ConcordanceV7.Self.activeVipFactionId = ally.loadID;
                }
            }
            Faction enemy = Find.FactionManager.FirstFactionOfDef(FactionDefOf.Pirate) ?? Find.FactionManager.RandomEnemyFaction();
            PawnKindDef killerKind = DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Gunner") ?? PawnKindDefOf.Colonist;
            Pawn killer = PawnGenerator.GeneratePawn(killerKind, enemy);
            GenSpawn.Spawn(killer, cell, map);
            AwakeningAndControlUtil.IllegalAwaken(killer, 1, 0f, 0f, false, false, "Mirage", null, 0f, "assassin");
            if (GameComponent_ConcordanceV7.Self != null)
                GameComponent_ConcordanceV7.Self.activeAssassinId = killer.thingIDNumber;
            SendStandardLetter(parms, killer);
            return true;
        }
    }

    public class IncidentWorker_TraderIntern : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null || !CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, CellFinder.EdgeRoadChance_Friendly, out IntVec3 cell)) return false;
            Pawn intern = PawnGenerator.GeneratePawn(PawnKindDefOf.Colonist, Faction.OfPlayer);
            GenSpawn.Spawn(intern, cell, map);
            AwakeningAndControlUtil.LegalAwaken(intern, 1, 0f, 0f, "Alchemy", false, "trader_intern");
            if (GameComponent_ConcordanceV7.Self != null)
            {
                GameComponent_ConcordanceV7.Self.activeInternId = intern.thingIDNumber;
                GameComponent_ConcordanceV7.Self.internExpiryTick = Find.TickManager.TicksGame + 600000; // 10 days
            }
            Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
            sil.stackCount = 180;
            DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, new[] { sil }, 90, false, false, false);
            GameComponent_ConcordanceV4.Self?.AddLog($"Прибыл стажёр {intern.LabelShortCap} на 10 дней (+180 серебра авансом, ещё 300 по выпуску).");
            SendStandardLetter(parms, intern);
            return true;
        }
    }

    public class IncidentWorker_CrystalStormHarvest : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            IntVec3 spot = CellFinder.RandomClosewalkCellNear(map.Center, map, 18);
            for (int i = 0; i < 3; i++)
            {
                IntVec3 c = CellFinder.RandomClosewalkCellNear(spot, map, 5);
                Thing crys = ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal);
                crys.stackCount = Rand.Range(3, 6);
                GenPlace.TryPlaceThing(crys, c, map, ThingPlaceMode.Near);
            }
            GameComponent_ConcordanceV4.Self?.AddLog("После бури выросли кристаллы маны — успейте собрать!");
            SendStandardLetter(parms, new TargetInfo(spot, map));
            return true;
        }
    }

    public class IncidentWorker_MessengerBird : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            var v7 = GameComponent_ConcordanceV7.Self;
            if (v7 != null)
            {
                v7.RefreshGazette();
                v7.globalRumors = Mathf.Clamp(v7.globalRumors + 8f, -100f, 100f);
            }
            Faction ally = Find.FactionManager.AllFactionsVisible.FirstOrDefault(f => !f.IsPlayer && !f.HostileTo(Faction.OfPlayer) && !f.def.hidden);
            ally?.TryAffectGoodwillWith(Faction.OfPlayer, 8, false, false);
            GameComponent_ConcordanceV4.Self?.AddLog("Прилетела птица-посыльная: свежие новости мира, +8 к слухам и +8 к отношениям с соседями!");
            SendStandardLetter(parms, LookTargets.Invalid);
            return true;
        }
    }

    public class IncidentWorker_SiegeStagingCamp : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            var v7 = GameComponent_ConcordanceV7.Self;
            if (v7 == null) return false;
            v7.siegeCampActive = true;
            Faction enemy = Find.FactionManager.RandomEnemyFaction();
            v7.siegeFactionId = enemy?.loadID ?? -1;
            GameComponent_ConcordanceV4.Self?.AddLog("На краю карты замечен лагерь подготовки к осаде! Выкрасть припасы или договориться можно во вкладке V7.");
            SendStandardLetter(parms, LookTargets.Invalid);
            return true;
        }
    }
}
