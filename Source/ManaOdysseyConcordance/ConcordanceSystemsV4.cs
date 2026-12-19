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
    public enum MagePreset : byte
    {
        Balanced = 0,   // Охрана / Универсал
        Combat = 1,     // Бой
        Peaceful = 2,   // Мирный быт
    }

    public enum MageAlignment : byte
    {
        Neutral = 0,
        Peacemaker = 1,
        Merciless = 2,
    }

    public class ComboSpec
    {
        public string Id;
        public string SchoolA;
        public string SchoolB;
        public string EnName;
        public string RuName;
        public string EnDesc;
        public string RuDesc;
    }

    public class CrystalContract : IExposable
    {
        public string affinity = "Restraint";
        public int required = 5;
        public int rewardSilver = 650;
        public int expiresTick = 0;

        public void ExposeData()
        {
            Scribe_Values.Look(ref affinity, "affinity", "Restraint");
            Scribe_Values.Look(ref required, "required", 5);
            Scribe_Values.Look(ref rewardSilver, "rewardSilver", 650);
            Scribe_Values.Look(ref expiresTick, "expiresTick", 0);
        }
    }

    public class GameComponent_ConcordanceV4 : GameComponent
    {
        public static GameComponent_ConcordanceV4 Self => Current.Game?.GetComponent<GameComponent_ConcordanceV4>();

        // #1 Discovered divergent branches
        public HashSet<string> discoveredDivergents = new HashSet<string>();
        // #2 Discovered cross-school combos
        public HashSet<string> discoveredCombos = new HashSet<string>();
        // #79 Mage presets
        private Dictionary<int, int> magePresets = new Dictionary<int, int>();
        // #56 Dynamic alignment & karma score (-100 .. +100)
        private Dictionary<int, int> mageKarma = new Dictionary<int, int>();
        // #58 Secret Council double agents (pawnIDs)
        public HashSet<int> doubleAgents = new HashSet<int>();
        // #4 Guild rank (0..5), tax tracking, fake license holders, parole collars
        public int guildRank = 0;
        public float bankDebtSilver = 0f;
        public int nextTaxTick = 900000;
        public int nextBankInterestTick = 900000;
        // #67 House Reputation (-100 .. +100) & #69 Sanctuary City ("Free City")
        public float houseReputation = 0f;
        public bool freeCityDeclared = false;
        // #27 Crystal supply contracts
        public List<CrystalContract> activeContracts = new List<CrystalContract>();
        // #17 Ground corruption & #20 Battle echoes (mapID:cellIndex -> intensity)
        private Dictionary<string, float> corruptedCells = new Dictionary<string, float>();
        private Dictionary<string, float> battleEchoCells = new Dictionary<string, float>();
        // #15 Active conditional curses (pawnID -> curseKey)
        private Dictionary<int, string> conditionalCurses = new Dictionary<int, string>();
        // #20 Last cast tracking for cross-school combos
        private Dictionary<int, string> lastNatureByTarget = new Dictionary<int, string>();
        private Dictionary<int, int> lastNatureTickByTarget = new Dictionary<int, int>();
        // #13 Seasons (0 = Normal, 1 = QuietMana, 2 = RiftStorm, 3 = AcademyFestival)
        public int currentSeasonEvent = 0;
        public int seasonEndTick = 0;
        // #3 Low-bloodshed peaceful bonus counter
        public int capturedAliveCount = 0;
        public int enemiesKilledCount = 0;
        // #7 Journal log (last 60 entries)
        public List<string> journal = new List<string>();
        // #52 Friendly refugee settlements spawned
        public int refugeeSettlements = 0;
        // #32 Reprogrammed golems counter
        public int golemsClaimed = 0;
        // #25 Living staff kill/cast XP
        private Dictionary<int, int> livingWeaponCasts = new Dictionary<int, int>();
        // #91 Raid leader shock tracking per map
        private Dictionary<int, int> trackedRaidLeaders = new Dictionary<int, int>();
        // #97 Training XP ticks
        private int lastPeriodicTick = 0;

        public GameComponent_ConcordanceV4(Game game) { }

        public void AddLog(string entry)
        {
            if (string.IsNullOrEmpty(entry)) return;
            int day = GenDate.DaysPassed;
            journal.Insert(0, $"[D{day}] {entry}");
            if (journal.Count > 60) journal.RemoveAt(journal.Count - 1);
        }

        public MagePreset GetPreset(Pawn p)
        {
            if (p == null) return MagePreset.Balanced;
            return magePresets.TryGetValue(p.thingIDNumber, out int v) ? (MagePreset)Mathf.Clamp(v, 0, 2) : MagePreset.Balanced;
        }

        public void SetPreset(Pawn p, MagePreset preset)
        {
            if (p == null) return;
            magePresets[p.thingIDNumber] = (int)preset;
        }

        public int GetKarma(Pawn p) => p != null && mageKarma.TryGetValue(p.thingIDNumber, out int k) ? k : 0;

        public MageAlignment GetAlignment(Pawn p)
        {
            int k = GetKarma(p);
            if (k >= 25) return MageAlignment.Peacemaker;
            if (k <= -25) return MageAlignment.Merciless;
            return MageAlignment.Neutral;
        }

        public void ShiftKarma(Pawn p, int delta)
        {
            if (p == null) return;
            int k = Mathf.Clamp(GetKarma(p) + delta, -100, 100);
            mageKarma[p.thingIDNumber] = k;
        }

        public void RegisterDivergent(string key)
        {
            if (string.IsNullOrEmpty(key)) return;
            if (discoveredDivergents.Add(key))
            {
                AddLog($"Открыта отклонённая ветка: {key}");
            }
        }

        public void RegisterCombo(string comboId, string label)
        {
            if (discoveredCombos.Add(comboId))
            {
                AddLog($"Открыто комбо: {label}");
                Messages.Message($"MOC_Msg_ComboUnlocked".Translate(label), MessageTypeDefOf.PositiveEvent, false);
            }
        }

        public void AddCorruption(Map map, IntVec3 cell, float amt)
        {
            if (map == null || ConcordanceMod.Settings?.enableGroundCorruption == false) return;
            string k = $"{map.uniqueID}:{cell.x},{cell.z}";
            corruptedCells[k] = Mathf.Clamp((corruptedCells.TryGetValue(k, out float cur) ? cur : 0f) + amt, 0f, 100f);
        }

        public int CleanseCorruption(Map map, IntVec3 center, float radius)
        {
            if (map == null) return 0;
            string prefix = $"{map.uniqueID}:";
            int cleared = 0;
            foreach (string k in corruptedCells.Keys.Where(x => x.StartsWith(prefix)).ToList())
            {
                string[] xz = k.Substring(prefix.Length).Split(',');
                if (xz.Length != 2) continue;
                IntVec3 c = new IntVec3(int.Parse(xz[0]), 0, int.Parse(xz[1]));
                if (c.DistanceTo(center) <= radius)
                {
                    corruptedCells.Remove(k);
                    cleared++;
                }
            }
            return cleared;
        }

        public int CountCorruption(Map map)
        {
            if (map == null) return 0;
            string prefix = $"{map.uniqueID}:";
            return corruptedCells.Keys.Count(x => x.StartsWith(prefix));
        }

        public bool IsCellCorrupted(Map map, IntVec3 c)
        {
            if (map == null) return false;
            return corruptedCells.ContainsKey($"{map.uniqueID}:{c.x},{c.z}");
        }

        public void AddBattleEcho(Map map, IntVec3 cell, float amt = 10f)
        {
            if (map == null) return;
            string k = $"{map.uniqueID}:{cell.x},{cell.z}";
            battleEchoCells[k] = Mathf.Clamp((battleEchoCells.TryGetValue(k, out float cur) ? cur : 0f) + amt, 0f, 100f);
        }

        public float ConsumeNearestEcho(Map map, IntVec3 center, float radius)
        {
            if (map == null) return 0f;
            string prefix = $"{map.uniqueID}:";
            foreach (string k in battleEchoCells.Keys.Where(x => x.StartsWith(prefix)).ToList())
            {
                string[] xz = k.Substring(prefix.Length).Split(',');
                if (xz.Length != 2) continue;
                IntVec3 c = new IntVec3(int.Parse(xz[0]), 0, int.Parse(xz[1]));
                if (c.DistanceTo(center) <= radius)
                {
                    float val = battleEchoCells[k];
                    battleEchoCells.Remove(k);
                    return val;
                }
            }
            return 0f;
        }

        public int CountEchoes(Map map)
        {
            if (map == null) return 0;
            string prefix = $"{map.uniqueID}:";
            return battleEchoCells.Keys.Count(x => x.StartsWith(prefix));
        }

        public void SetCurse(Pawn p, string curseKey)
        {
            if (p == null) return;
            if (string.IsNullOrEmpty(curseKey)) conditionalCurses.Remove(p.thingIDNumber);
            else conditionalCurses[p.thingIDNumber] = curseKey;
        }

        public string GetCurse(Pawn p) => p != null && conditionalCurses.TryGetValue(p.thingIDNumber, out string k) ? k : null;

        public void RecordSpellHitForCombo(Pawn caster, Pawn target, string school)
        {
            if (target == null || string.IsNullOrEmpty(school) || ConcordanceMod.Settings?.enableCrossSchoolCombos == false) return;
            int now = Find.TickManager.TicksGame;
            int tid = target.thingIDNumber;
            if (lastNatureByTarget.TryGetValue(tid, out string prev) && lastNatureTickByTarget.TryGetValue(tid, out int pt)
                && now - pt <= 600 && prev != school)
            {
                ComboReactionSystem.TryTrigger(caster, target, prev, school);
            }
            lastNatureByTarget[tid] = school;
            lastNatureTickByTarget[tid] = now;
        }

        public void RecordLivingWeaponCast(ThingWithComps weapon, Pawn owner)
        {
            if (weapon == null) return;
            int id = weapon.thingIDNumber;
            int n = (livingWeaponCasts.TryGetValue(id, out int c) ? c : 0) + 1;
            livingWeaponCasts[id] = n;
            if (n == 50 || n == 100 || n == 200)
            {
                AddLog($"Живой посох {weapon.LabelShortCap} пробудил силу ({n} кастов)!");
                Messages.Message($"MOC_Msg_LivingStaffLevel".Translate(weapon.LabelShortCap, n), owner, MessageTypeDefOf.PositiveEvent, false);
                CompManaCast mc = owner?.TryGetComp<CompManaCast>();
                if (mc != null) mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + 40f));
            }
        }

        public int GetLivingWeaponCasts(ThingWithComps w) => w != null && livingWeaponCasts.TryGetValue(w.thingIDNumber, out int c) ? c : 0;

        public void EnsureContracts()
        {
            int now = Find.TickManager.TicksGame;
            activeContracts.RemoveAll(c => c.expiresTick > 0 && now > c.expiresTick);
            if (activeContracts.Count >= 2) return;
            string[] pool = ConcordanceAffinities.All.Select(a => a.Key).ToArray();
            string aff = pool[Rand.Range(0, pool.Length)];
            int req = Rand.Range(2, 6);
            activeContracts.Add(new CrystalContract
            {
                affinity = aff,
                required = req,
                rewardSilver = req * 240 + Rand.Range(100, 260),
                expiresTick = now + 900000 // 15 days
            });
        }

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            if (now - lastPeriodicTick < 2500) return; // roughly once per game hour
            lastPeriodicTick = now;

            // End seasonal event
            if (currentSeasonEvent != 0 && now >= seasonEndTick)
            {
                AddLog("Сезонное явление маны завершилось.");
                currentSeasonEvent = 0;
            }

            // Quiet Mana season eases Council stars gently
            if (currentSeasonEvent == 1 && GameComponent_Notoriety.Self != null && GameComponent_Notoriety.Self.Stars > 0.2f)
            {
                AwakeningAndControlUtil.ReduceCouncilHeat(0.03f, null);
            }

            // Free City status attracts slight Council irritation if unregistered mages present
            if (freeCityDeclared && Rand.Chance(0.10f))
            {
                houseReputation = Mathf.Clamp(houseReputation + 0.5f, -100f, 100f);
            }

            // Guild Rank salary every tax cycle (~15 days)
            if (now >= nextTaxTick)
            {
                nextTaxTick = now + 900000;
                if (guildRank > 0 && Find.CurrentMap != null)
                {
                    int stipend = guildRank * 180;
                    Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
                    sil.stackCount = stipend;
                    DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(Find.CurrentMap), Find.CurrentMap, new[] { sil }, 90, false, false, false);
                    AddLog($"Жалование Гильдии (ранг {guildRank}): +{stipend} серебра.");
                }
            }

            // Magic Bank interest (~15 days)
            if (bankDebtSilver > 0f && now >= nextBankInterestTick)
            {
                nextBankInterestTick = now + 900000;
                bankDebtSilver *= 1.12f;
                if (bankDebtSilver > 1500f)
                {
                    AddLog($"Просрочка перед Магическим банком ({bankDebtSilver:F0} серебра) — розыск Совета вырос!");
                    Pawn debtor = Find.CurrentMap?.mapPawns?.FreeColonistsSpawned?.FirstOrDefault();
                    if (debtor != null) GameComponent_Notoriety.Raise(debtor, 0.35f, "Magic bank debt");
                }
            }

            // Ensure trading crystal contracts stay refreshed
            if (activeContracts.Count == 0 && Rand.Chance(0.25f)) EnsureContracts();

            // Check raid leader capture/down shock (#91) & conditional curses (#15)
            CheckConditionalCursesAndSmartAI();
        }

        private void CheckConditionalCursesAndSmartAI()
        {
            foreach (Pawn p in PawnsFinder.AllMaps_FreeColonistsSpawned)
            {
                // #15 Conditional curse auto-resolution
                string curse = GetCurse(p);
                if (curse == "Sleepless" && p.needs?.rest != null && p.needs.rest.CurLevel < 0.15f)
                {
                    SetCurse(p, null);
                    AddLog($"{p.LabelShortCap} выдержал испытание и снял проклятие бессонницы!");
                    Messages.Message("MOC_Msg_CurseBroken".Translate(p.LabelShortCap), p, MessageTypeDefOf.PositiveEvent, false);
                }
                else if (curse == "SilentVow" && p.Drafted == false && p.health?.hediffSet != null)
                {
                    // Eased when resting calmly inside Sanctum aura
                    HediffDef ser = ConcordanceDefOf.MOC_SerenityAura;
                    if (ser != null && p.health.hediffSet.HasHediff(ser))
                    {
                        SetCurse(p, null);
                        Messages.Message("MOC_Msg_CurseBroken".Translate(p.LabelShortCap), p, MessageTypeDefOf.PositiveEvent, false);
                    }
                }

                // #17 Mild mood sting standing on corrupted soil
                if (p.Spawned && IsCellCorrupted(p.Map, p.Position))
                {
                    HediffDef cor = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_ManaCorruption");
                    if (cor != null && !p.health.hediffSet.HasHediff(cor)) p.health.AddHediff(cor);
                }
            }

            // #91 Check raid leader loss shock on player maps
            foreach (Map map in Find.Maps)
            {
                if (!map.IsPlayerHome) continue;
                var hostiles = map.mapPawns.AllPawnsSpawned.Where(x => !x.Dead && x.RaceProps.Humanlike && x.HostileTo(Faction.OfPlayer)).ToList();
                if (hostiles.Count < 3) { trackedRaidLeaders.Remove(map.uniqueID); continue; }
                Pawn leader = hostiles.FirstOrDefault(x => x.kindDef.combatPower >= 100f) ?? hostiles.OrderByDescending(x => x.kindDef.combatPower).FirstOrDefault();
                if (leader == null) continue;
                if (!trackedRaidLeaders.ContainsKey(map.uniqueID))
                {
                    trackedRaidLeaders[map.uniqueID] = leader.thingIDNumber;
                }
                else
                {
                    int lid = trackedRaidLeaders[map.uniqueID];
                    Pawn prev = map.mapPawns.AllPawnsSpawned.FirstOrDefault(x => x.thingIDNumber == lid);
                    if (prev == null || prev.Dead || prev.Downed || prev.IsPrisonerOfColony)
                    {
                        trackedRaidLeaders.Remove(map.uniqueID);
                        AddLog("Командир рейда выведен из строя — решимость врагов резко упала!");
                        Messages.Message("MOC_Msg_LeaderShock".Translate(), MessageTypeDefOf.PositiveEvent, false);
                        foreach (Pawn h in hostiles)
                        {
                            AwakeningAndControlUtil.AddTimedHediff(h, ConcordanceDefOf.MOC_Dazzled, 25f, 1f);
                            h.health?.AddHediff(ConcordanceDefOf.MOC_SurrenderOffer);
                        }
                    }
                }
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref discoveredDivergents, "discoveredDivergents", LookMode.Value);
            Scribe_Collections.Look(ref discoveredCombos, "discoveredCombos", LookMode.Value);
            Scribe_Collections.Look(ref magePresets, "magePresets", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref mageKarma, "mageKarma", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref doubleAgents, "doubleAgents", LookMode.Value);
            Scribe_Collections.Look(ref activeContracts, "activeContracts", LookMode.Deep);
            Scribe_Collections.Look(ref corruptedCells, "corruptedCells", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref battleEchoCells, "battleEchoCells", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref conditionalCurses, "conditionalCurses", LookMode.Value, LookMode.Value);
            Scribe_Collections.Look(ref journal, "journal", LookMode.Value);
            Scribe_Collections.Look(ref livingWeaponCasts, "livingWeaponCasts", LookMode.Value, LookMode.Value);

            Scribe_Values.Look(ref guildRank, "guildRank", 0);
            Scribe_Values.Look(ref bankDebtSilver, "bankDebtSilver", 0f);
            Scribe_Values.Look(ref nextTaxTick, "nextTaxTick", 900000);
            Scribe_Values.Look(ref nextBankInterestTick, "nextBankInterestTick", 900000);
            Scribe_Values.Look(ref houseReputation, "houseReputation", 0f);
            Scribe_Values.Look(ref freeCityDeclared, "freeCityDeclared", false);
            Scribe_Values.Look(ref currentSeasonEvent, "currentSeasonEvent", 0);
            Scribe_Values.Look(ref seasonEndTick, "seasonEndTick", 0);
            Scribe_Values.Look(ref capturedAliveCount, "capturedAliveCount", 0);
            Scribe_Values.Look(ref enemiesKilledCount, "enemiesKilledCount", 0);
            Scribe_Values.Look(ref refugeeSettlements, "refugeeSettlements", 0);
            Scribe_Values.Look(ref golemsClaimed, "golemsClaimed", 0);

            if (discoveredDivergents == null) discoveredDivergents = new HashSet<string>();
            if (discoveredCombos == null) discoveredCombos = new HashSet<string>();
            if (magePresets == null) magePresets = new Dictionary<int, int>();
            if (mageKarma == null) mageKarma = new Dictionary<int, int>();
            if (doubleAgents == null) doubleAgents = new HashSet<int>();
            if (activeContracts == null) activeContracts = new List<CrystalContract>();
            if (corruptedCells == null) corruptedCells = new Dictionary<string, float>();
            if (battleEchoCells == null) battleEchoCells = new Dictionary<string, float>();
            if (conditionalCurses == null) conditionalCurses = new Dictionary<int, string>();
            if (journal == null) journal = new List<string>();
            if (livingWeaponCasts == null) livingWeaponCasts = new Dictionary<int, int>();
        }
    }

    // =========================================================================
    // #2 Cross-School Combo Reactions (8 Unique Pairs + Discovery Log)
    // =========================================================================

    public static class ComboReactionSystem
    {
        public static readonly ComboSpec[] All =
        {
            new ComboSpec { Id = "TarFire", SchoolA = "Alchemy", SchoolB = "Fire", EnName = "Caravan Inferno", RuName = "Караванное пламя", EnDesc = "Alchemy tar ignited by Fire detonates in smoke and flame.", RuDesc = "Смола Алхимии + Огонь: взрывной дым и ожог." },
            new ComboSpec { Id = "StormMagnet", SchoolA = "Weather", SchoolB = "Magnetism", EnName = "Rail Tempest", RuName = "Рельсовая буря", EnDesc = "Wet Weather plus Magnetism deals massive EMP shock.", RuDesc = "Погода + Магнетизм: усиленный ЭМИ-разряд по врагам и мехам." },
            new ComboSpec { Id = "GravMirage", SchoolA = "Gravity", SchoolB = "Mirage", EnName = "Gravitational Lens", RuName = "Гравитационная линза", EnDesc = "Bends light around foes, dazzling and pulling them together.", RuDesc = "Гравитация + Мираж: ослепляет и стягивает группу." },
            new ComboSpec { Id = "DreamRestraint", SchoolA = "Dream", SchoolB = "Restraint", EnName = "Velvet Capture", RuName = "Бархатный плен", EnDesc = "Sedates targets peacefully and grants bonus Word Reputation.", RuDesc = "Сон + Оковы: мягкое усыпление и двойная Репутация слова." },
            new ComboSpec { Id = "SanctumBastion", SchoolA = "Sanctum", SchoolB = "Bastion", EnName = "Hallowed Bulwark", RuName = "Освящённый бастион", EnDesc = "Purges corruption and wraps nearby defenders in shields.", RuDesc = "Святилище + Бастион: очищает скверну и даёт щит защитникам." },
            new ComboSpec { Id = "ChronicleRunes", SchoolA = "Chronicle", SchoolB = "Runes", EnName = "Encoded Blueprint", RuName = "Записанная схема", EnDesc = "Grants crafting/intel XP and restores mana on allies nearby.", RuDesc = "Летопись + Руны: опыт и восполнение маны союзникам." },
            new ComboSpec { Id = "AstralWeather", SchoolA = "Astral", SchoolB = "Weather", EnName = "Aurora Shelter", RuName = "Купол сияния", EnDesc = "Calms storms and shields colonists against harsh environments.", RuDesc = "Астрал + Погода: тёплый защитный карман в бурю." },
            new ComboSpec { Id = "BeastTether", SchoolA = "Beastcraft", SchoolB = "Tether", EnName = "Pack Soul-Link", RuName = "Узы стаи", EnDesc = "Links handler and beast, tending wounds and raising morale.", RuDesc = "Звероводство + Нити: лечит питомцев и бойцов рядом." },
        };

        public static void TryTrigger(Pawn caster, Pawn target, string sA, string sB)
        {
            if (target?.Map == null) return;
            foreach (ComboSpec c in All)
            {
                bool match = (c.SchoolA == sA && c.SchoolB == sB) || (c.SchoolA == sB && c.SchoolB == sA);
                if (!match) continue;
                GameComponent_ConcordanceV4.Self?.RegisterCombo(c.Id, c.RuName);
                MoteMaker.ThrowText(target.DrawPos, target.Map, $"COMBO: {c.EnName}!", new Color(1f, 0.88f, 0.38f), 2.5f);

                switch (c.Id)
                {
                    case "TarFire":
                        GenExplosion.DoExplosion(target.Position, target.Map, 2.9f, DamageDefOf.Flame, caster, 14);
                        GasUtility.AddGas(target.Position, target.Map, GasType.BlindSmoke, 3.0f);
                        break;
                    case "StormMagnet":
                        target.TakeDamage(new DamageInfo(DamageDefOf.EMP, 35f, 1f, -1f, caster));
                        target.TakeDamage(new DamageInfo(DamageDefOf.Stun, 12f, 0f, -1f, caster));
                        break;
                    case "GravMirage":
                        AwakeningAndControlUtil.AddTimedHediff(target, ConcordanceDefOf.MOC_Dazzled, 20f, 1f);
                        AwakeningAndControlUtil.AddTimedHediff(target, ConcordanceDefOf.MOC_ZeroG, 12f, 1f);
                        break;
                    case "DreamRestraint":
                        AwakeningAndControlUtil.AddTimedHediff(target, ConcordanceDefOf.MOC_Sedated, 35f, 0.85f);
                        if (target.Faction != null && !target.Faction.IsPlayer)
                            GameComponent_Concordance.Self?.AdjustWordRep(target.Faction, 4f);
                        break;
                    case "SanctumBastion":
                        GameComponent_ConcordanceV4.Self?.CleanseCorruption(target.Map, target.Position, 6f);
                        foreach (Pawn a in target.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(target.Position) <= 8f))
                            AwakeningAndControlUtil.AddTimedHediff(a, ConcordanceDefOf.MOC_SwornShield, 45f, 1f);
                        break;
                    case "ChronicleRunes":
                        foreach (Pawn a in target.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(target.Position) <= 8f))
                        {
                            a.skills?.GetSkill(SkillDefOf.Crafting)?.Learn(450f, true);
                            CompManaCast mc = a.TryGetComp<CompManaCast>();
                            if (mc != null) mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + 20f));
                        }
                        break;
                    case "AstralWeather":
                        foreach (Pawn a in target.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(target.Position) <= 10f))
                            AwakeningAndControlUtil.AddTimedHediff(a, ConcordanceDefOf.MOC_SerenityAura, 40f, 1f);
                        break;
                    case "BeastTether":
                        foreach (Pawn a in target.Map.mapPawns.AllPawnsSpawned.Where(x => x.Faction == Faction.OfPlayer && x.Position.DistanceTo(target.Position) <= 8f))
                            a.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault()?.Heal(18f);
                        break;
                }
                break;
            }
        }
    }

    // =========================================================================
    // #16 Core Burnout, #21 Ritual Circles, #22 Familiars, #92 Mech Hijack
    // =========================================================================

    public class SpellEffect_RitualCirclePulse : SpellEffect
    {
        public int minMages = 2;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null) return;
            List<Pawn> mages = run.map.mapPawns.FreeColonistsSpawned
                .Where(p => p.Position.DistanceTo(run.caster.Position) <= 6f && p.TryGetComp<CompManaCore>()?.IsMage == true)
                .ToList();
            float power = mages.Count >= minMages ? 1f + (mages.Count - 1) * 0.65f : 0.6f;
            if (mages.Count >= 3)
            {
                GameComponent_ConcordanceV4.Self?.AddLog($"Ритуальный круг ({mages.Count} магов) усилен!");
                MoteMaker.ThrowText(run.caster.DrawPos, run.map, $"CIRCLE x{mages.Count}!", Color.cyan, 2.5f);
            }
            foreach (Pawn a in run.map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(moment.pos.ToIntVec3()) <= 12f))
            {
                AwakeningAndControlUtil.AddTimedHediff(a, ConcordanceDefOf.MOC_SwornShield, 60f * power, 1f);
                CompManaCast mc = a.TryGetComp<CompManaCast>();
                if (mc != null) mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + 25f * power));
            }
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_SummonFamiliar : SpellEffect
    {
        public string familiarKind = "MOC_Familiar_Lantern";

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null) return;
            PawnKindDef kd = DefDatabase<PawnKindDef>.GetNamedSilentFail(familiarKind)
                ?? DefDatabase<PawnKindDef>.GetNamedSilentFail("MOC_CrystalEaterKind");
            if (kd == null) return;
            Pawn fam = PawnGenerator.GeneratePawn(kd, Faction.OfPlayer);
            GenSpawn.Spawn(fam, moment.pos.ToIntVec3().IsValid ? moment.pos.ToIntVec3() : run.caster.Position, run.map);
            GameComponent_ConcordanceV4.Self?.AddLog($"{run.caster.LabelShortCap} призвал фамильяра {fam.LabelShortCap}.");
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_HijackMech : SpellEffect
    {
        public float durationSeconds = 30f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (!(moment.thing is Pawn mech) || !mech.RaceProps.IsMechanoid || mech.Dead) return;
            mech.SetFaction(Faction.OfPlayer);
            AwakeningAndControlUtil.AddTimedHediff(mech, ConcordanceDefOf.MOC_TruceSilence, durationSeconds, 1f);
            GameComponent_ConcordanceV4.Self?.AddLog($"{run.caster.LabelShortCap} перехватил меха {mech.LabelShortCap}!");
            MoteMaker.ThrowText(mech.DrawPos, mech.Map, "HIJACKED!", new Color(0.45f, 0.90f, 1f), 2.5f);
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_ReadBattleEcho : SpellEffect
    {
        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null || run.caster?.skills == null) return;
            float val = GameComponent_ConcordanceV4.Self?.ConsumeNearestEcho(run.map, moment.pos.ToIntVec3(), 10f) ?? 0f;
            if (val <= 0f)
            {
                Messages.Message("MOC_Msg_NoEcho".Translate(), run.caster, MessageTypeDefOf.NeutralEvent, false);
                return;
            }
            float xp = val * 180f;
            run.caster.skills.GetSkill(SkillDefOf.Intellectual)?.Learn(xp, true);
            run.caster.skills.GetSkill(SkillDefOf.Shooting)?.Learn(xp * 0.6f, true);
            MoteMaker.ThrowText(run.caster.DrawPos, run.map, $"+{xp:F0} XP", new Color(0.95f, 0.85f, 0.45f), 2.2f);
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_ApplyConditionalCurse : SpellEffect
    {
        public string curseKey = "Sleepless";

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn p = moment.thing as Pawn;
            if (p == null) return;
            GameComponent_ConcordanceV4.Self?.SetCurse(p, curseKey);
            AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_AwakeningRecoil, 45f, 0.5f);
            MoteMaker.ThrowText(p.DrawPos, p.Map, $"CURSE: {curseKey}", new Color(0.9f, 0.4f, 0.6f), 2.5f);
            EffectUtil.HitThing(run, moment);
        }
    }
}
