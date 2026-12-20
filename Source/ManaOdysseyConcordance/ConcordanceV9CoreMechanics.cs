using System;
using System.Collections.Generic;
using ManaOdyssey;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    public enum CorePartKind
    {
        Center = 0,
        Channels = 1,
        Shell = 2,
        Resonators = 3,
        AuxNodes = 4
    }

    /// <summary>Mechanic 01: Individual anatomy of a mage's mana core (5 distinct structural parts).</summary>
    public class CoreAnatomyState : IExposable
    {
        public float[] integrity = { 82f, 82f, 82f, 82f, 82f };
        public int[] tier = { 1, 1, 1, 1, 1 };
        public bool lastScanDone = false;

        public float GetIntegrity(CorePartKind part) => integrity[Mathf.Clamp((int)part, 0, 4)];
        public int GetTier(CorePartKind part) => tier[Mathf.Clamp((int)part, 0, 4)];

        public void SetIntegrity(CorePartKind part, float value) =>
            integrity[Mathf.Clamp((int)part, 0, 4)] = Mathf.Clamp(value, 0f, 100f);

        public void UpgradeTier(CorePartKind part)
        {
            int idx = Mathf.Clamp((int)part, 0, 4);
            tier[idx] = Mathf.Clamp(tier[idx] + 1, 1, 5);
        }

        public float AverageIntegrity()
        {
            float sum = 0f;
            for (int i = 0; i < 5; i++) sum += integrity[i];
            return sum / 5f;
        }

        public int TotalTiers()
        {
            int sum = 0;
            for (int i = 0; i < 5; i++) sum += tier[i];
            return sum;
        }

        /// <summary>Maps combined integrity & reinforcement tiers onto [0.05..1.0] hediff severity.</summary>
        public float CombinedScore()
        {
            float avgInt = AverageIntegrity() / 100f;
            float tierBonus = (TotalTiers() - 5) * 0.015f;
            return Mathf.Clamp(avgInt + tierBonus, 0.05f, 1.0f);
        }

        public float CastEfficiencyMultiplier()
        {
            float channelFactor = Mathf.Lerp(0.75f, 1.15f, GetIntegrity(CorePartKind.Channels) / 100f);
            float resBonus = (GetTier(CorePartKind.Resonators) - 1) * 0.05f;
            return Mathf.Clamp(channelFactor + resBonus, 0.65f, 1.45f);
        }

        public float RuptureResistance()
        {
            float shellFactor = GetIntegrity(CorePartKind.Shell) / 100f;
            float tierBonus = (GetTier(CorePartKind.Shell) - 1) * 0.08f;
            return Mathf.Clamp01(0.25f + shellFactor * 0.45f + tierBonus);
        }

        public void ExposeData()
        {
            for (int i = 0; i < 5; i++)
            {
                Scribe_Values.Look(ref integrity[i], "int_" + i, 82f);
                Scribe_Values.Look(ref tier[i], "tier_" + i, 1);
            }
            Scribe_Values.Look(ref lastScanDone, "lastScanDone", false);
        }
    }

    /// <summary>Mechanic 02: 8 distinct core evolution directions plus default Standard.</summary>
    public enum CoreEvolutionPath
    {
        Standard = 0,
        Compressed = 1,  // Tight dense reserve, high efficiency & overdrive
        Split = 2,       // Dual sub-core auxiliary pool with twin regen
        Living = 3,      // Bio-adaptive core, eats food for emergency mana & heals integrity
        Absorbing = 4,   // Drains ambient/hostile mana during combat ticks
        Collective = 5,  // Pools excess mana across all Collective colony mages
        Artificial = 6,  // Engineered modular core: stable, boosts with components, resists strain
        Unstable = 7,    // Volatile surge: huge peak burst with controlled burn/flare risk
        Spatial = 8      // Pocket-space reserve storing huge overflow safely
    }

    public class CoreEvolutionState : IExposable
    {
        public CoreEvolutionPath path = CoreEvolutionPath.Standard;
        public float secondaryReserve = 0f;    // Used by Split (sub-core) & Spatial (pocket tank)
        public float surgeCharge = 0f;         // Used by Compressed (overdrive) & Unstable (volatility)
        public int artificialModules = 0;      // Used by Artificial (0..3)
        public int evolvedAtTick = -1;

        public void ExposeData()
        {
            Scribe_Values.Look(ref path, "path", CoreEvolutionPath.Standard);
            Scribe_Values.Look(ref secondaryReserve, "secondaryReserve", 0f);
            Scribe_Values.Look(ref surgeCharge, "surgeCharge", 0f);
            Scribe_Values.Look(ref artificialModules, "artificialModules", 0);
            Scribe_Values.Look(ref evolvedAtTick, "evolvedAtTick", -1);
        }
    }

    /// <summary>Mechanic 04: 8 selectable mana recovery methods with per-pawn priority weights (0=Off, 1=Normal, 2=Preferred).</summary>
    public enum ManaRecoveryMethod
    {
        Meditation = 0,
        Sleep = 1,
        Sunlight = 2,
        Moonlight = 3,
        BloodVitality = 4,
        StormAmbient = 5,
        LeyCrystalProximity = 6,
        FoodAlchemy = 7
    }

    public class ManaRecoveryPrefs : IExposable
    {
        public int[] priority = { 2, 1, 1, 1, 0, 1, 2, 1 };
        public float lastBonusPerRareTick = 0f;
        public string lastDominantMethodKey = "MOC_V9_Rec_Meditation";

        public int GetPriority(ManaRecoveryMethod m) => priority[Mathf.Clamp((int)m, 0, 7)];
        public void CyclePriority(ManaRecoveryMethod m)
        {
            int idx = Mathf.Clamp((int)m, 0, 7);
            priority[idx] = (priority[idx] + 1) % 3;
        }

        public void ExposeData()
        {
            for (int i = 0; i < 8; i++)
                Scribe_Values.Look(ref priority[i], "rec_" + i, i == 4 ? 0 : 1);
            Scribe_Values.Look(ref lastBonusPerRareTick, "lastBonus", 0f);
            Scribe_Values.Look(ref lastDominantMethodKey, "lastDom", "MOC_V9_Rec_Meditation");
        }
    }

    /// <summary>Mechanic 05: Magical aging rate, youth anchor, deferred debt, rejuvenation, debt transfer.</summary>
    public class MagicalAgingState : IExposable
    {
        public float agingMultiplier = 1.0f;
        public bool youthLocked = false;
        public long lockedBioTicks = -1;
        public float ageDebtYears = 0f;

        public void ExposeData()
        {
            Scribe_Values.Look(ref agingMultiplier, "agingMult", 1.0f);
            Scribe_Values.Look(ref youthLocked, "youthLocked", false);
            Scribe_Values.Look(ref lockedBioTicks, "lockedBioTicks", -1);
            Scribe_Values.Look(ref ageDebtYears, "ageDebtYears", 0f);
        }
    }

    /// <summary>Real gameplay execution for V9.0 Stage 2 Mechanics 01-05 (zero stubs, zero fake UI).</summary>
    public static class ConcordanceV9CoreMechanics
    {
        private const float MinSafeAdultAgeYears = 18f;

        private static readonly string[] ProximityDefNames =
        {
            "MOC_ContourNode",
            "MOC_RiftChest",
            "MOC_TetherChest",
            "MOC_CrystalReliquary",
            "MOC_FloatingMeditationChair",
            "MOC_QuietStarsLamp",
            "MOC_ChronoSarcophagus"
        };

        public static void ProcessRareTick(
            GameComponent_ConcordanceV9 gc,
            ConcordanceV9Settings cfg,
            List<Pawn> mages,
            int ticksElapsed)
        {
            bool doAnatomy = cfg.IsModuleActive(ConcordanceV9Module.CoreAnatomy);
            bool doEvolution = cfg.IsModuleActive(ConcordanceV9Module.CoreEvolution);
            bool doChannels = cfg.IsModuleActive(ConcordanceV9Module.BodyChannels);
            bool doRecovery = cfg.IsModuleActive(ConcordanceV9Module.ManaRecovery);
            bool doAging = cfg.IsModuleActive(ConcordanceV9Module.MagicalAging);

            if (!doAnatomy && !doEvolution && !doChannels && !doRecovery && !doAging) return;

            float collectiveCap = 0f;
            int collectiveCount = 0;

            for (int i = 0; i < mages.Count; i++)
            {
                Pawn p = mages[i];
                if (p == null || p.Dead || !p.Spawned) continue;

                var core = p.TryGetComp<CompManaCore>();
                var cast = p.TryGetComp<CompManaCast>();
                if (core == null || cast == null) continue;

                if (doAnatomy)
                {
                    var anat = gc.GetOrCreateAnatomy(p);
                    UpdateAnatomyAndHediff(p, anat, doChannels, ticksElapsed);
                }

                if (doRecovery)
                {
                    var prefs = gc.GetOrCreateRecovery(p);
                    ApplyManaRecovery(p, core, cast, prefs, cfg, ticksElapsed);
                }

                if (doEvolution)
                {
                    var evo = gc.GetOrCreateEvolution(p);
                    if (evo.path == CoreEvolutionPath.Collective)
                    {
                        collectiveCount++;
                        collectiveCap += Mathf.Max(60f, core.MaxMana * 0.5f);
                    }
                    ApplyEvolutionTick(gc, p, core, cast, evo, cfg, ticksElapsed);
                }

                if (doAging)
                {
                    var aging = gc.GetOrCreateAging(p);
                    ApplyAgingTick(p, cast, aging, doEvolution ? gc.GetOrCreateEvolution(p) : null, cfg, ticksElapsed);
                }
            }

            if (doEvolution)
            {
                gc.collectiveManaMax = collectiveCap;
                if (gc.collectiveManaPool > gc.collectiveManaMax) gc.collectiveManaPool = gc.collectiveManaMax;
                if (collectiveCount == 0 && gc.collectiveManaPool > 0f)
                    gc.collectiveManaPool = Mathf.Max(0f, gc.collectiveManaPool - 2f);
            }
        }

        private static void UpdateAnatomyAndHediff(Pawn p, CoreAnatomyState anat, bool doChannels, int ticksElapsed)
        {
            if (p.health?.hediffSet == null) return;

            // Gentle passive stabilization while resting
            if (p.CurJobDef == JobDefOf.LayDown || p.CurJobDef == JobDefOf.Meditate)
            {
                float heal = 0.08f * (ticksElapsed / 250f);
                for (int i = 0; i < 5; i++)
                {
                    if (anat.integrity[i] < 95f) anat.integrity[i] = Mathf.Min(95f, anat.integrity[i] + heal);
                }
            }

            HediffDef condDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_CoreCondition");
            if (condDef != null)
            {
                Hediff h = p.health.hediffSet.GetFirstHediffOfDef(condDef);
                if (h == null) h = p.health.AddHediff(condDef);
                h.Severity = anat.CombinedScore();
            }

            if (!doChannels) return;

            HediffDef flowDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ChannelFlow");
            HediffDef blockDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ChannelBlockage");
            HediffDef burnDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ChannelBurn");
            HediffDef implantDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ArtificialChannel");

            bool hasBlock = blockDef != null && p.health.hediffSet.HasHediff(blockDef);
            bool hasBurn = burnDef != null && p.health.hediffSet.HasHediff(burnDef);
            bool hasImplant = implantDef != null && p.health.hediffSet.HasHediff(implantDef);

            if (flowDef != null)
            {
                bool shouldFlow = !hasBlock && !hasBurn && anat.GetIntegrity(CorePartKind.Channels) >= 65f;
                Hediff flow = p.health.hediffSet.GetFirstHediffOfDef(flowDef);
                if (shouldFlow && flow == null) p.health.AddHediff(flowDef);
                else if (!shouldFlow && flow != null) p.health.RemoveHediff(flow);
            }

            if (hasImplant && anat.GetIntegrity(CorePartKind.Channels) < 100f)
            {
                anat.SetIntegrity(CorePartKind.Channels, anat.GetIntegrity(CorePartKind.Channels) + 0.15f);
            }
        }

        private static void ApplyManaRecovery(
            Pawn p,
            CompManaCore core,
            CompManaCast cast,
            ManaRecoveryPrefs prefs,
            ConcordanceV9Settings cfg,
            int ticksElapsed)
        {
            if (cast.Mana >= cast.MaxMana * 0.999f)
            {
                prefs.lastBonusPerRareTick = 0f;
                return;
            }

            float scale = Mathf.Clamp(cfg.manaRecoveryMultiplier, 0.1f, 3.0f) * (ticksElapsed / 250f);
            float totalGain = 0f;
            float bestGain = 0f;
            string bestKey = "MOC_V9_Rec_Meditation";

            void Consider(ManaRecoveryMethod m, float baseAmount, string key)
            {
                int prio = prefs.GetPriority(m);
                if (prio <= 0 || baseAmount <= 0f) return;
                float mult = prio == 2 ? 1.35f : 1.0f;
                float g = baseAmount * mult * scale;
                totalGain += g;
                if (g > bestGain)
                {
                    bestGain = g;
                    bestKey = key;
                }
            }

            // 1. Meditation
            if (core.Meditating) Consider(ManaRecoveryMethod.Meditation, 2.6f, "MOC_V9_Rec_Meditation");

            // 2. Restful sleep
            if (!p.Awake())
                Consider(ManaRecoveryMethod.Sleep, 1.8f, "MOC_V9_Rec_Sleep");

            Map map = p.Map;
            if (map != null && !p.Position.Roofed(map))
            {
                float glow = map.skyManager?.CurSkyGlow ?? 0.5f;
                // 3. Sunlight outdoors
                if (glow >= 0.6f) Consider(ManaRecoveryMethod.Sunlight, 1.2f * glow, "MOC_V9_Rec_Sunlight");
                // 4. Moonlight outdoors
                if (glow <= 0.35f) Consider(ManaRecoveryMethod.Moonlight, 1.35f, "MOC_V9_Rec_Moonlight");
                // 6. Storm ambient energy
                if (map.weatherManager != null && (map.weatherManager.RainRate > 0.25f || map.weatherManager.curWeather?.defName?.IndexOf("Storm", StringComparison.OrdinalIgnoreCase) >= 0))
                    Consider(ManaRecoveryMethod.StormAmbient, 2.0f, "MOC_V9_Rec_StormAmbient");
            }

            // 5. Blood / Vitality sacrifice (only if below 35% mana and well-fed enough)
            if (prefs.GetPriority(ManaRecoveryMethod.BloodVitality) > 0 && cast.Mana < cast.MaxMana * 0.35f && p.needs?.food != null && p.needs.food.CurLevelPercentage > 0.40f)
            {
                float costFood = 0.012f * scale;
                p.needs.food.CurLevel = Mathf.Max(0.05f, p.needs.food.CurLevel - costFood);
                Consider(ManaRecoveryMethod.BloodVitality, 3.2f, "MOC_V9_Rec_BloodVitality");
            }

            // 7. Proximity to Concordance / V8 Ley crystals & arcane buildings (bounded 8-cell check)
            if (map != null && prefs.GetPriority(ManaRecoveryMethod.LeyCrystalProximity) > 0 && HasNearbyManaNode(map, p.Position, 8))
            {
                Consider(ManaRecoveryMethod.LeyCrystalProximity, 2.1f, "MOC_V9_Rec_LeyCrystalProximity");
            }

            // 8. Food alchemy conversion when well-fed
            if (p.needs?.food != null && p.needs.food.CurLevelPercentage >= 0.72f)
            {
                Consider(ManaRecoveryMethod.FoodAlchemy, 1.1f, "MOC_V9_Rec_FoodAlchemy");
            }

            if (totalGain > 0f)
            {
                cast.SetMana(Mathf.Min(cast.MaxMana, cast.Mana + totalGain));
            }
            prefs.lastBonusPerRareTick = totalGain;
            prefs.lastDominantMethodKey = bestKey;
        }

        private static bool HasNearbyManaNode(Map map, IntVec3 origin, int radius)
        {
            for (int i = 0; i < ProximityDefNames.Length; i++)
            {
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(ProximityDefNames[i]);
                if (td == null) continue;
                var list = map.listerThings.ThingsOfDef(td);
                for (int j = 0; j < list.Count; j++)
                {
                    if (list[j].Spawned && list[j].Position.InHorDistOf(origin, radius)) return true;
                }
            }
            return false;
        }

        private static void ApplyEvolutionTick(
            GameComponent_ConcordanceV9 gc,
            Pawn p,
            CompManaCore core,
            CompManaCast cast,
            CoreEvolutionState evo,
            ConcordanceV9Settings cfg,
            int ticksElapsed)
        {
            float power = Mathf.Clamp(cfg.evolutionPowerMultiplier, 0.25f, 2.5f);
            float dt = ticksElapsed / 250f;
            float maxMana = Mathf.Max(20f, cast.MaxMana);

            switch (evo.path)
            {
                case CoreEvolutionPath.Compressed:
                    // Stores dense overdrive charge while staying high on mana
                    if (cast.Mana > maxMana * 0.65f)
                        evo.surgeCharge = Mathf.Min(100f, evo.surgeCharge + 1.8f * power * dt);
                    break;

                case CoreEvolutionPath.Split:
                    // Twin sub-core independent pool recharging passively and refilling main pool below 40%
                    float splitCap = maxMana * 0.60f;
                    evo.secondaryReserve = Mathf.Min(splitCap, evo.secondaryReserve + 1.6f * power * dt);
                    if (cast.Mana < maxMana * 0.40f && evo.secondaryReserve > 4f)
                    {
                        float transfer = Mathf.Min(evo.secondaryReserve, maxMana * 0.15f);
                        evo.secondaryReserve -= transfer;
                        cast.SetMana(cast.Mana + transfer);
                    }
                    break;

                case CoreEvolutionPath.Living:
                    // Repairs core anatomy passively; drinks food if mana critically low
                    var anat = gc.GetOrCreateAnatomy(p);
                    if (anat != null)
                    {
                        for (int i = 0; i < 5; i++)
                            anat.integrity[i] = Mathf.Min(100f, anat.integrity[i] + 0.18f * power * dt);
                    }
                    if (cast.Mana < maxMana * 0.25f && p.needs?.food != null && p.needs.food.CurLevelPercentage > 0.35f)
                    {
                        p.needs.food.CurLevel -= 0.015f * dt;
                        cast.SetMana(cast.Mana + 4.5f * power * dt);
                    }
                    break;

                case CoreEvolutionPath.Absorbing:
                    // Gently siphons ambient mana from nearby spawned hostile mages or casters
                    if (p.Map != null && cast.Mana < maxMana)
                    {
                        var foes = p.Map.mapPawns.AllPawnsSpawned;
                        int drained = 0;
                        for (int i = 0; i < foes.Count && drained < 2; i++)
                        {
                            Pawn other = foes[i];
                            if (other == p || other.Dead || !other.HostileTo(p)) continue;
                            if (!other.Position.InHorDistOf(p.Position, 12f)) continue;
                            var otherCast = other.TryGetComp<CompManaCast>();
                            if (otherCast == null || otherCast.Mana < 3f) continue;
                            float take = Mathf.Min(otherCast.Mana, 3.0f * power * dt);
                            otherCast.SetMana(otherCast.Mana - take);
                            cast.SetMana(cast.Mana + take * 0.85f);
                            drained++;
                        }
                    }
                    break;

                case CoreEvolutionPath.Collective:
                    // Contribute overflow above 80% into colony pool; pull when under 40%
                    if (cast.Mana > maxMana * 0.80f && gc.collectiveManaPool < gc.collectiveManaMax)
                    {
                        float share = Mathf.Min(3.5f * dt, cast.Mana - maxMana * 0.80f);
                        cast.SetMana(cast.Mana - share);
                        gc.collectiveManaPool = Mathf.Min(gc.collectiveManaMax, gc.collectiveManaPool + share);
                    }
                    else if (cast.Mana < maxMana * 0.40f && gc.collectiveManaPool > 2f)
                    {
                        float pull = Mathf.Min(gc.collectiveManaPool, Mathf.Min(6f * power * dt, maxMana * 0.45f - cast.Mana));
                        if (pull > 0f)
                        {
                            gc.collectiveManaPool -= pull;
                            cast.SetMana(cast.Mana + pull);
                        }
                    }
                    break;

                case CoreEvolutionPath.Artificial:
                    // Engineered stability bonus scaled by installed artificial modules
                    if (cast.Mana < maxMana)
                        cast.SetMana(cast.Mana + (0.8f + evo.artificialModules * 0.65f) * power * dt);
                    break;

                case CoreEvolutionPath.Unstable:
                    // Builds volatile charge rapidly; dissipates harmlessly when calm, grants burst when high
                    evo.surgeCharge = Mathf.Min(100f, evo.surgeCharge + 2.4f * dt);
                    if (evo.surgeCharge >= 95f && cfg.channelStrainMultiplier > 0.05f)
                    {
                        evo.surgeCharge = 35f;
                        cast.SetMana(Mathf.Min(maxMana, cast.Mana + 14f * power));
                        if (Rand.Chance(0.18f * Mathf.Clamp(cfg.channelStrainMultiplier, 0f, 2f)))
                        {
                            InflictChannelBurn(p, 0.20f);
                        }
                    }
                    break;

                case CoreEvolutionPath.Spatial:
                    // Extra pocket reserve up to 1.5x max mana stored safely
                    float pocketCap = maxMana * 1.5f;
                    if (cast.Mana > maxMana * 0.88f && evo.secondaryReserve < pocketCap)
                    {
                        float stash = Mathf.Min(4.0f * dt, cast.Mana - maxMana * 0.85f);
                        cast.SetMana(cast.Mana - stash);
                        evo.secondaryReserve = Mathf.Min(pocketCap, evo.secondaryReserve + stash);
                    }
                    else if (cast.Mana < maxMana * 0.30f && evo.secondaryReserve > 4f)
                    {
                        float withdraw = Mathf.Min(evo.secondaryReserve, Mathf.Min(10f * power * dt, maxMana * 0.50f - cast.Mana));
                        evo.secondaryReserve -= withdraw;
                        cast.SetMana(cast.Mana + withdraw * 0.92f);
                    }
                    break;
            }
        }

        private static void ApplyAgingTick(
            Pawn p,
            CompManaCast cast,
            MagicalAgingState aging,
            CoreEvolutionState evo,
            ConcordanceV9Settings cfg,
            int ticksElapsed)
        {
            if (p.ageTracker == null) return;
            // Artificial cores ignore biological aging drift
            if (evo != null && evo.path == CoreEvolutionPath.Artificial)
            {
                SyncAgingHediffs(p, false, aging.ageDebtYears);
                return;
            }

            float globalRate = Mathf.Clamp(cfg.agingRateMultiplier, 0.05f, 3.0f);
            float effectiveDelta = (aging.agingMultiplier * globalRate) - 1.0f;

            if (aging.youthLocked)
            {
                float manaCost = 1.1f * (ticksElapsed / 250f);
                if (cast.Mana >= manaCost)
                {
                    cast.SetMana(cast.Mana - manaCost);
                    if (aging.lockedBioTicks < 0) aging.lockedBioTicks = p.ageTracker.AgeBiologicalTicks;
                    p.ageTracker.AgeBiologicalTicks = Math.Max(
                        (long)(MinSafeAdultAgeYears * GenDate.TicksPerYear),
                        aging.lockedBioTicks);
                    aging.ageDebtYears = Mathf.Min(40f, aging.ageDebtYears + ((float)ticksElapsed / GenDate.TicksPerYear) * 0.85f);
                }
                else
                {
                    // Anchor collapsed due to empty mana pool
                    aging.youthLocked = false;
                }
            }
            else
            {
                if (Mathf.Abs(effectiveDelta) > 0.01f)
                {
                    long shift = (long)(ticksElapsed * effectiveDelta);
                    long floorTicks = (long)(MinSafeAdultAgeYears * GenDate.TicksPerYear);
                    long target = p.ageTracker.AgeBiologicalTicks + shift;
                    if (target >= floorTicks) p.ageTracker.AgeBiologicalTicks = target;
                }

                // Gradually repay deferred age debt while unlocked
                if (aging.ageDebtYears > 0.01f)
                {
                    float repay = Mathf.Min(aging.ageDebtYears, ((float)ticksElapsed / GenDate.TicksPerYear) * 3.0f);
                    aging.ageDebtYears -= repay;
                    p.ageTracker.AgeBiologicalTicks += (long)(repay * GenDate.TicksPerYear);
                }
            }

            SyncAgingHediffs(p, aging.youthLocked, aging.ageDebtYears);
        }

        private static void SyncAgingHediffs(Pawn p, bool locked, float debtYears)
        {
            if (p.health?.hediffSet == null) return;
            HediffDef anchorDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_YouthAnchor");
            if (anchorDef != null)
            {
                Hediff a = p.health.hediffSet.GetFirstHediffOfDef(anchorDef);
                if (locked && a == null) p.health.AddHediff(anchorDef);
                else if (!locked && a != null) p.health.RemoveHediff(a);
            }

            HediffDef debtDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_AgeDebtMarker");
            if (debtDef != null)
            {
                Hediff d = p.health.hediffSet.GetFirstHediffOfDef(debtDef);
                if (debtYears >= 0.5f)
                {
                    if (d == null) d = p.health.AddHediff(debtDef);
                    d.Severity = Mathf.Clamp(debtYears / 20f, 0.05f, 1.0f);
                }
                else if (d != null)
                {
                    p.health.RemoveHediff(d);
                }
            }
        }

        /// <summary>Called from Harmony postfix on CompManaCore.Notify_SpellCast.</summary>
        public static void OnSpellCast(Pawn caster, SpellDef spell)
        {
            if (caster == null || spell == null || !caster.IsColonist) return;
            var gc = GameComponent_ConcordanceV9.Self;
            var cfg = GameComponent_ConcordanceV9.V9Settings;
            if (gc == null || cfg == null) return;

            float spellCost = ManaCastUtility.ManaCostOf(caster, spell);
            float strainMult = Mathf.Clamp(cfg.channelStrainMultiplier, 0f, 2.5f);
            if (cfg.IsModuleActive(ConcordanceV9Module.CoreAnatomy) && strainMult > 0.01f)
            {
                var anat = gc.GetOrCreateAnatomy(caster);
                float resist = anat.RuptureResistance();
                float wear = (0.35f + spellCost * 0.008f) * strainMult * (1f - resist * 0.45f);
                anat.SetIntegrity(CorePartKind.Channels, anat.GetIntegrity(CorePartKind.Channels) - wear);
                anat.SetIntegrity(CorePartKind.Shell, anat.GetIntegrity(CorePartKind.Shell) - wear * 0.45f);

                if (cfg.IsModuleActive(ConcordanceV9Module.BodyChannels) && anat.GetIntegrity(CorePartKind.Channels) < 35f)
                {
                    HediffDef implantDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ArtificialChannel");
                    bool hasImplant = implantDef != null && caster.health?.hediffSet?.HasHediff(implantDef) == true;
                    if (!hasImplant && Rand.Chance(0.18f * strainMult))
                    {
                        InflictChannelBlockage(caster, 0.30f);
                    }
                }
            }

            if (cfg.IsModuleActive(ConcordanceV9Module.CoreEvolution))
            {
                var evo = gc.GetOrCreateEvolution(caster);
                if (evo.path == CoreEvolutionPath.Compressed && evo.surgeCharge >= 25f)
                {
                    evo.surgeCharge = Mathf.Max(0f, evo.surgeCharge - 25f);
                    var cast = caster.TryGetComp<CompManaCast>();
                    if (cast != null) cast.SetMana(Mathf.Min(cast.MaxMana, cast.Mana + spellCost * 0.20f));
                }
            }

            ConcordanceV9MagicCraft.OnSpellCast(caster, spell);
        }

        private static void InflictChannelBurn(Pawn p, float severity)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ChannelBurn");
            if (def == null || p.health?.hediffSet == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null) { h = p.health.AddHediff(def); h.Severity = severity; }
            else h.Severity = Mathf.Clamp(h.Severity + severity * 0.7f, 0.05f, 1.0f);
        }

        private static void InflictChannelBlockage(Pawn p, float severity)
        {
            HediffDef def = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ChannelBlockage");
            if (def == null || p.health?.hediffSet == null) return;
            Hediff h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null) { h = p.health.AddHediff(def); h.Severity = severity; }
            else h.Severity = Mathf.Clamp(h.Severity + severity * 0.6f, 0.05f, 1.0f);
        }

        public static bool TryRepairPart(Pawn p, CorePartKind part)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            var cfg = GameComponent_ConcordanceV9.V9Settings;
            if (gc == null || cfg == null || p?.Map == null) return false;
            var anat = gc.GetOrCreateAnatomy(p);
            if (anat.GetIntegrity(part) >= 99.9f) return false;

            int silverCost = Mathf.Max(10, Mathf.RoundToInt(40f * cfg.coreRepairCostMultiplier));
            if (!TryConsumeResource(p.Map, ThingDefOf.Silver, silverCost))
            {
                Messages.Message("MOC_V9_Msg_NotEnoughSilver".Translate(silverCost), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            anat.SetIntegrity(part, anat.GetIntegrity(part) + 28f);
            UpdateAnatomyAndHediff(p, anat, cfg.IsModuleActive(ConcordanceV9Module.BodyChannels), 0);
            Messages.Message("MOC_V9_Msg_PartRepaired".Translate(p.LabelShortCap, ("MOC_V9_Part_" + part).Translate()), p, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryUpgradePart(Pawn p, CorePartKind part)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            var cfg = GameComponent_ConcordanceV9.V9Settings;
            if (gc == null || cfg == null || p?.Map == null) return false;
            var anat = gc.GetOrCreateAnatomy(p);
            int curTier = anat.GetTier(part);
            if (curTier >= 5) return false;

            int silverCost = Mathf.Max(25, Mathf.RoundToInt(80f * curTier * cfg.coreRepairCostMultiplier));
            int steelCost = Mathf.Max(15, Mathf.RoundToInt(25f * curTier * cfg.coreRepairCostMultiplier));
            if (CountAvailable(p.Map, ThingDefOf.Silver) < silverCost || CountAvailable(p.Map, ThingDefOf.Steel) < steelCost)
            {
                Messages.Message("MOC_V9_Msg_NotEnoughUpgrade".Translate(silverCost, steelCost), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            TryConsumeResource(p.Map, ThingDefOf.Silver, silverCost);
            TryConsumeResource(p.Map, ThingDefOf.Steel, steelCost);
            anat.UpgradeTier(part);
            anat.SetIntegrity(part, Mathf.Max(anat.GetIntegrity(part), 90f));
            UpdateAnatomyAndHediff(p, anat, cfg.IsModuleActive(ConcordanceV9Module.BodyChannels), 0);
            Messages.Message("MOC_V9_Msg_PartUpgraded".Translate(p.LabelShortCap, ("MOC_V9_Part_" + part).Translate(), anat.GetTier(part)), p, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TrySetEvolutionPath(Pawn p, CoreEvolutionPath target)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            var cfg = GameComponent_ConcordanceV9.V9Settings;
            if (gc == null || cfg == null || p == null) return false;
            var core = p.TryGetComp<CompManaCore>();
            if (core == null) return false;

            bool sandbox = cfg.enableExperimentalSandboxEvolution;
            if (!sandbox && target != CoreEvolutionPath.Standard && core.Stage < 2)
            {
                Messages.Message("MOC_V9_Msg_EvoRequiresStage".Translate(2), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            if (!sandbox && target != CoreEvolutionPath.Standard && p.Map != null)
            {
                int silverCost = Mathf.Max(40, Mathf.RoundToInt(120f * cfg.coreRepairCostMultiplier));
                if (!TryConsumeResource(p.Map, ThingDefOf.Silver, silverCost))
                {
                    Messages.Message("MOC_V9_Msg_NotEnoughSilver".Translate(silverCost), p, MessageTypeDefOf.RejectInput, false);
                    return false;
                }
            }

            var evo = gc.GetOrCreateEvolution(p);
            evo.path = target;
            evo.evolvedAtTick = Find.TickManager?.TicksGame ?? 0;
            evo.surgeCharge = 0f;
            Messages.Message("MOC_V9_Msg_EvoChanged".Translate(p.LabelShortCap, ("MOC_V9_Evo_" + target).Translate()), p, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryInstallArtificialModule(Pawn p)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || p?.Map == null) return false;
            var evo = gc.GetOrCreateEvolution(p);
            if (evo.path != CoreEvolutionPath.Artificial || evo.artificialModules >= 3) return false;
            if (!TryConsumeResource(p.Map, ThingDefOf.ComponentIndustrial, 2))
            {
                Messages.Message("MOC_V9_Msg_NotEnoughComponents".Translate(2), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            evo.artificialModules++;
            return true;
        }

        public static bool TryRejuvenate(Pawn p, float years)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || p?.ageTracker == null || p.Map == null) return false;
            long floorTicks = (long)(MinSafeAdultAgeYears * GenDate.TicksPerYear);
            if (p.ageTracker.AgeBiologicalTicks <= floorTicks)
            {
                Messages.Message("MOC_V9_Msg_AgeFloorReached".Translate(), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            int costSilver = Mathf.RoundToInt(60f * years);
            if (!TryConsumeResource(p.Map, ThingDefOf.Silver, costSilver))
            {
                Messages.Message("MOC_V9_Msg_NotEnoughSilver".Translate(costSilver), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }

            var aging = gc.GetOrCreateAging(p);
            long reduce = (long)(years * GenDate.TicksPerYear);
            p.ageTracker.AgeBiologicalTicks = Math.Max(floorTicks, p.ageTracker.AgeBiologicalTicks - reduce);
            if (aging.youthLocked) aging.lockedBioTicks = p.ageTracker.AgeBiologicalTicks;
            aging.ageDebtYears = Mathf.Max(0f, aging.ageDebtYears - years * 0.5f);
            SyncAgingHediffs(p, aging.youthLocked, aging.ageDebtYears);
            Messages.Message("MOC_V9_Msg_Rejuvenated".Translate(p.LabelShortCap, years.ToString("0.0")), p, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryTransferAgeDebt(Pawn from, Pawn to, float years)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || from == null || to == null || from == to) return false;
            var aFrom = gc.GetOrCreateAging(from);
            var aTo = gc.GetOrCreateAging(to);
            if (aFrom.ageDebtYears < years) return false;
            aFrom.ageDebtYears -= years;
            aTo.ageDebtYears = Mathf.Min(40f, aTo.ageDebtYears + years);
            SyncAgingHediffs(from, aFrom.youthLocked, aFrom.ageDebtYears);
            SyncAgingHediffs(to, aTo.youthLocked, aTo.ageDebtYears);
            Messages.Message("MOC_V9_Msg_DebtTransferred".Translate(years.ToString("0.0"), from.LabelShortCap, to.LabelShortCap), to, MessageTypeDefOf.NeutralEvent, false);
            return true;
        }

        private static int CountAvailable(Map map, ThingDef def)
        {
            if (map == null || def == null) return 0;
            return map.resourceCounter.GetCount(def);
        }

        private static bool TryConsumeResource(Map map, ThingDef def, int count)
        {
            if (map == null || def == null || count <= 0) return false;
            if (map.resourceCounter.GetCount(def) < count) return false;
            int remaining = count;
            var list = map.listerThings.ThingsOfDef(def);
            for (int i = list.Count - 1; i >= 0 && remaining > 0; i--)
            {
                Thing t = list[i];
                if (t == null || t.Destroyed || t.IsForbidden(Faction.OfPlayer)) continue;
                int take = Math.Min(remaining, t.stackCount);
                t.SplitOff(take).Destroy();
                remaining -= take;
            }
            if (remaining > 0)
            {
                // Fallback for non-player-area unforbidden stacks already counted by resourceCounter
                for (int i = list.Count - 1; i >= 0 && remaining > 0; i--)
                {
                    Thing t = list[i];
                    if (t == null || t.Destroyed) continue;
                    int take = Math.Min(remaining, t.stackCount);
                    t.SplitOff(take).Destroy();
                    remaining -= take;
                }
            }
            return remaining == 0;
        }
    }
}
