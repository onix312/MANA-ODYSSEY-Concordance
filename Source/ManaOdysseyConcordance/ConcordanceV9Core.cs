using System;
using System.Collections.Generic;
using System.Diagnostics;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    /// <summary>
    /// All 38 toggleable V9.0 "Age of Magic" categories covering the 46 approved mechanics
    /// (mechanics 27, 29, 37, 40 intentionally excluded).
    /// </summary>
    public enum ConcordanceV9Module
    {
        CoreAnatomy = 0,          // 01
        CoreEvolution = 1,        // 02
        BodyChannels = 2,         // 03
        ManaRecovery = 3,         // 04
        MagicalAging = 4,         // 05
        SpellBuilder = 5,         // 06
        ElementalReactions = 6,   // 07
        SpellEvolution = 7,       // 08
        RuneProgramming = 8,      // 09
        InterruptedCasting = 9,   // 10
        ActiveDuels = 10,         // 11
        DomainsRework = 11,       // 12
        CombatFormations = 12,    // 13
        SpellInterception = 13,   // 14
        NonLethalSurrender = 14,  // 15
        AcademyAndMentoring = 15, // 16-17
        AwakeningPaths = 16,      // 18
        MagicalLiteracy = 17,     // 19
        MagicHeredity = 18,       // 20 (Biotech-aware)
        ManaPowerGrid = 19,       // 21
        NonElectricChains = 20,   // 22
        GolemBuilder = 21,        // 23
        EvolvingArtifacts = 22,   // 24
        DynamicEconomy = 23,      // 25
        WorldManaFlows = 24,      // 26
        AnimalEvolution = 25,     // 28
        ExpeditionsAndRuins = 26, // 30
        CouncilAndLaws = 27,      // 31-32
        InvestigationsAndCults = 28, // 33-34
        WorldFactionSim = 29,     // 35
        PersonalityAndDreams = 30,// 36, 38
        Familiars = 31,           // 39
        PocketDimensionsAndLiving = 32, // 41-42
        RoomsTransportMobile = 33,// 43-45
        ResearchAndCustomSchool = 34,   // 46-48
        MegaprojectsAndEndings = 35,    // 49-50
        DoctrinesAndProfessions = 36,   // 10 doctrines + 20 professions
        CrossDLCSynergies = 37    // 5 DLC modules + 8 cross-DLC synergies
    }

    /// <summary>9 configuration presets specified for V9.0.</summary>
    public enum ConcordanceV9Preset
    {
        ClassicMO,
        Recommended,
        Full,
        Lite,
        PeacefulMagic,
        MagicIndustry,
        HardcoreMagic,
        Sandbox,
        Custom
    }

    public sealed class ConcordanceV9ModuleMeta
    {
        public readonly ConcordanceV9Module module;
        public readonly string key;
        public readonly string requiredDlcPackageId;
        public readonly bool requiresRestart;
        public readonly string implementedTag;
        public readonly ConcordanceV9Module[] dependencies;

        public ConcordanceV9ModuleMeta(
            ConcordanceV9Module module,
            string key,
            string implementedTag,
            bool requiresRestart = false,
            string requiredDlcPackageId = null,
            params ConcordanceV9Module[] dependencies)
        {
            this.module = module;
            this.key = key;
            this.implementedTag = implementedTag;
            this.requiresRestart = requiresRestart;
            this.requiredDlcPackageId = requiredDlcPackageId;
            this.dependencies = dependencies ?? Array.Empty<ConcordanceV9Module>();
        }

        public bool Implemented => !string.IsNullOrEmpty(implementedTag);
    }

    public sealed class ConcordanceV9DLCSynergyInfo
    {
        public readonly string key;
        public readonly string dlcA;
        public readonly string dlcB;
        public ConcordanceV9DLCSynergyInfo(string key, string dlcA, string dlcB)
        {
            this.key = key;
            this.dlcA = dlcA;
            this.dlcB = dlcB;
        }
        public bool Active => ConcordanceV9DLC.IsActive(dlcA) && ConcordanceV9DLC.IsActive(dlcB);
    }

    /// <summary>Safe runtime detection for all 5 RimWorld DLCs and 8 cross-DLC synergies.</summary>
    public static class ConcordanceV9DLC
    {
        public const string RoyaltyId = "ludeon.rimworld.royalty";
        public const string IdeologyId = "ludeon.rimworld.ideology";
        public const string BiotechId = "ludeon.rimworld.biotech";
        public const string AnomalyId = "ludeon.rimworld.anomaly";
        public const string OdysseyId = "ludeon.rimworld.odyssey";

        public static readonly string[] AllDlcIds =
        {
            RoyaltyId, IdeologyId, BiotechId, AnomalyId, OdysseyId
        };

        public static readonly ConcordanceV9DLCSynergyInfo[] Synergies =
        {
            new ConcordanceV9DLCSynergyInfo("MOC_V9_Syn_RoyaltyBiotech", RoyaltyId, BiotechId),
            new ConcordanceV9DLCSynergyInfo("MOC_V9_Syn_RoyaltyIdeology", RoyaltyId, IdeologyId),
            new ConcordanceV9DLCSynergyInfo("MOC_V9_Syn_BiotechAnomaly", BiotechId, AnomalyId),
            new ConcordanceV9DLCSynergyInfo("MOC_V9_Syn_AnomalyOdyssey", AnomalyId, OdysseyId),
            new ConcordanceV9DLCSynergyInfo("MOC_V9_Syn_OdysseyRoyalty", OdysseyId, RoyaltyId),
            new ConcordanceV9DLCSynergyInfo("MOC_V9_Syn_OdysseyBiotech", OdysseyId, BiotechId),
            new ConcordanceV9DLCSynergyInfo("MOC_V9_Syn_IdeologyAnomaly", IdeologyId, AnomalyId),
            new ConcordanceV9DLCSynergyInfo("MOC_V9_Syn_BiotechIdeology", BiotechId, IdeologyId)
        };

        public static bool IsActive(string packageId)
        {
            if (string.IsNullOrEmpty(packageId)) return true;
            return ModsConfig.IsActive(packageId);
        }

        public static bool HasRoyalty => IsActive(RoyaltyId);
        public static bool HasIdeology => IsActive(IdeologyId);
        public static bool HasBiotech => IsActive(BiotechId);
        public static bool HasAnomaly => IsActive(AnomalyId);
        public static bool HasOdyssey => IsActive(OdysseyId);

        public static int ActiveDlcCount()
        {
            int count = 0;
            for (int i = 0; i < AllDlcIds.Length; i++)
                if (IsActive(AllDlcIds[i])) count++;
            return count;
        }

        public static int ActiveSynergyCount()
        {
            int count = 0;
            for (int i = 0; i < Synergies.Length; i++)
                if (Synergies[i].Active) count++;
            return count;
        }
    }

    /// <summary>Registry + Scribe-safe settings for all 38 V9.0 categories and 9 presets.</summary>
    public class ConcordanceV9Settings : IExposable
    {
        public static readonly ConcordanceV9ModuleMeta[] Catalog = BuildCatalog();

        public ConcordanceV9Preset activePreset = ConcordanceV9Preset.Recommended;
        public Dictionary<string, bool> moduleFlags = new Dictionary<string, bool>();
        public bool developerProfiler = false;
        public bool enableExperimentalSandboxEvolution = false;

        // Balance sliders
        public float manaRecoveryMultiplier = 1.0f;
        public float agingRateMultiplier = 1.0f;
        public float channelStrainMultiplier = 1.0f;
        public float coreRepairCostMultiplier = 1.0f;
        public float evolutionPowerMultiplier = 1.0f;

        private bool pendingRestartNotice;

        public ConcordanceV9Settings()
        {
            EnsureDefaults();
        }

        private static ConcordanceV9ModuleMeta[] BuildCatalog()
        {
            return new[]
            {
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.CoreAnatomy, "CoreAnatomy", "alpha.1"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.CoreEvolution, "CoreEvolution", "alpha.1", false, null, ConcordanceV9Module.CoreAnatomy),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.BodyChannels, "BodyChannels", "alpha.1", false, null, ConcordanceV9Module.CoreAnatomy),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.ManaRecovery, "ManaRecovery", "alpha.1"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.MagicalAging, "MagicalAging", "alpha.1", false, null, ConcordanceV9Module.CoreAnatomy),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.SpellBuilder, "SpellBuilder", "alpha.3"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.ElementalReactions, "ElementalReactions", "alpha.3"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.SpellEvolution, "SpellEvolution", "alpha.3"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.RuneProgramming, "RuneProgramming", "alpha.3"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.InterruptedCasting, "InterruptedCasting", "alpha.3"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.ActiveDuels, "ActiveDuels", "alpha.4"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.DomainsRework, "DomainsRework", "alpha.4"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.CombatFormations, "CombatFormations", "alpha.4"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.SpellInterception, "SpellInterception", "alpha.4"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.NonLethalSurrender, "NonLethalSurrender", "alpha.4"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.AcademyAndMentoring, "AcademyAndMentoring", "alpha.2"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.AwakeningPaths, "AwakeningPaths", "alpha.2"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.MagicalLiteracy, "MagicalLiteracy", "alpha.2"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.MagicHeredity, "MagicHeredity", "alpha.2", true, ConcordanceV9DLC.BiotechId),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.ManaPowerGrid, "ManaPowerGrid", "alpha.5"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.NonElectricChains, "NonElectricChains", "alpha.5", false, null, ConcordanceV9Module.ManaPowerGrid),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.GolemBuilder, "GolemBuilder", "alpha.5", false, null, ConcordanceV9Module.ManaPowerGrid),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.EvolvingArtifacts, "EvolvingArtifacts", "alpha.5"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.DynamicEconomy, "DynamicEconomy", "alpha.5"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.WorldManaFlows, "WorldManaFlows", "alpha.6"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.AnimalEvolution, "AnimalEvolution", "alpha.6"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.ExpeditionsAndRuins, "ExpeditionsAndRuins", "alpha.6", false, null, ConcordanceV9Module.WorldManaFlows),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.CouncilAndLaws, "CouncilAndLaws", "alpha.7"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.InvestigationsAndCults, "InvestigationsAndCults", "alpha.7", false, null, ConcordanceV9Module.CouncilAndLaws),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.WorldFactionSim, "WorldFactionSim", "alpha.7"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.PersonalityAndDreams, "PersonalityAndDreams", "alpha.8"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.Familiars, "Familiars", "alpha.8"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.PocketDimensionsAndLiving, "PocketDimensionsAndLiving", "alpha.9", true),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.RoomsTransportMobile, "RoomsTransportMobile", "alpha.9", true),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.ResearchAndCustomSchool, "ResearchAndCustomSchool", "alpha.10", true),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.MegaprojectsAndEndings, "MegaprojectsAndEndings", "alpha.10", true),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.DoctrinesAndProfessions, "DoctrinesAndProfessions", "alpha.11"),
                new ConcordanceV9ModuleMeta(ConcordanceV9Module.CrossDLCSynergies, "CrossDLCSynergies", "alpha.11")
            };
        }

        public static ConcordanceV9ModuleMeta GetMeta(ConcordanceV9Module module)
        {
            int idx = (int)module;
            if (idx >= 0 && idx < Catalog.Length && Catalog[idx].module == module) return Catalog[idx];
            for (int i = 0; i < Catalog.Length; i++)
                if (Catalog[i].module == module) return Catalog[i];
            return Catalog[0];
        }

        public void EnsureDefaults()
        {
            if (moduleFlags == null) moduleFlags = new Dictionary<string, bool>();
            for (int i = 0; i < Catalog.Length; i++)
            {
                string key = Catalog[i].key;
                if (!moduleFlags.ContainsKey(key)) moduleFlags[key] = true;
            }
        }

        public bool GetRaw(ConcordanceV9Module module)
        {
            EnsureDefaults();
            return moduleFlags.TryGetValue(GetMeta(module).key, out bool val) ? val : true;
        }

        public void SetRaw(ConcordanceV9Module module, bool enabled)
        {
            EnsureDefaults();
            var meta = GetMeta(module);
            bool prev = GetRaw(module);
            moduleFlags[meta.key] = enabled;
            if (prev != enabled)
            {
                activePreset = ConcordanceV9Preset.Custom;
                if (meta.requiresRestart) pendingRestartNotice = true;
            }
        }

        /// <summary>Returns true only if this module, its optional DLC, and all dependencies are active.</summary>
        public bool IsModuleActive(ConcordanceV9Module module)
        {
            var meta = GetMeta(module);
            if (!GetRaw(module)) return false;
            if (!ConcordanceV9DLC.IsActive(meta.requiredDlcPackageId)) return false;
            for (int i = 0; i < meta.dependencies.Length; i++)
            {
                if (!IsModuleActive(meta.dependencies[i])) return false;
            }
            return true;
        }

        public bool HasMissingDependency(ConcordanceV9Module module, out ConcordanceV9Module missing)
        {
            var meta = GetMeta(module);
            for (int i = 0; i < meta.dependencies.Length; i++)
            {
                if (!GetRaw(meta.dependencies[i]))
                {
                    missing = meta.dependencies[i];
                    return true;
                }
            }
            missing = ConcordanceV9Module.CoreAnatomy;
            return false;
        }

        public int CountEnabled()
        {
            EnsureDefaults();
            int n = 0;
            for (int i = 0; i < Catalog.Length; i++)
                if (GetRaw(Catalog[i].module)) n++;
            return n;
        }

        public int CountImplementedActive()
        {
            int n = 0;
            for (int i = 0; i < Catalog.Length; i++)
                if (Catalog[i].Implemented && IsModuleActive(Catalog[i].module)) n++;
            return n;
        }

        public bool PendingRestart => pendingRestartNotice;

        public void ApplyPreset(ConcordanceV9Preset preset)
        {
            EnsureDefaults();
            activePreset = preset;
            if (preset == ConcordanceV9Preset.Custom) return;

            // Start from explicit baseline per preset
            bool baseValue = preset == ConcordanceV9Preset.Full || preset == ConcordanceV9Preset.Recommended || preset == ConcordanceV9Preset.Sandbox;
            for (int i = 0; i < Catalog.Length; i++)
            {
                moduleFlags[Catalog[i].key] = baseValue;
            }

            switch (preset)
            {
                case ConcordanceV9Preset.ClassicMO:
                    for (int i = 0; i < Catalog.Length; i++) moduleFlags[Catalog[i].key] = false;
                    manaRecoveryMultiplier = 1.0f;
                    agingRateMultiplier = 1.0f;
                    channelStrainMultiplier = 0.0f;
                    coreRepairCostMultiplier = 1.0f;
                    evolutionPowerMultiplier = 1.0f;
                    enableExperimentalSandboxEvolution = false;
                    break;

                case ConcordanceV9Preset.Lite:
                    for (int i = 0; i < Catalog.Length; i++) moduleFlags[Catalog[i].key] = false;
                    moduleFlags[GetMeta(ConcordanceV9Module.CoreAnatomy).key] = true;
                    moduleFlags[GetMeta(ConcordanceV9Module.ManaRecovery).key] = true;
                    moduleFlags[GetMeta(ConcordanceV9Module.BodyChannels).key] = true;
                    moduleFlags[GetMeta(ConcordanceV9Module.CrossDLCSynergies).key] = true;
                    manaRecoveryMultiplier = 1.15f;
                    agingRateMultiplier = 1.0f;
                    channelStrainMultiplier = 0.65f;
                    coreRepairCostMultiplier = 0.75f;
                    evolutionPowerMultiplier = 1.0f;
                    enableExperimentalSandboxEvolution = false;
                    break;

                case ConcordanceV9Preset.PeacefulMagic:
                    moduleFlags[GetMeta(ConcordanceV9Module.ActiveDuels).key] = false;
                    moduleFlags[GetMeta(ConcordanceV9Module.InterruptedCasting).key] = false;
                    moduleFlags[GetMeta(ConcordanceV9Module.InvestigationsAndCults).key] = false;
                    manaRecoveryMultiplier = 1.25f;
                    agingRateMultiplier = 0.85f;
                    channelStrainMultiplier = 0.45f;
                    coreRepairCostMultiplier = 0.70f;
                    evolutionPowerMultiplier = 1.10f;
                    enableExperimentalSandboxEvolution = false;
                    break;

                case ConcordanceV9Preset.MagicIndustry:
                    for (int i = 0; i < Catalog.Length; i++) moduleFlags[Catalog[i].key] = false;
                    moduleFlags[GetMeta(ConcordanceV9Module.CoreAnatomy).key] = true;
                    moduleFlags[GetMeta(ConcordanceV9Module.CoreEvolution).key] = true;
                    moduleFlags[GetMeta(ConcordanceV9Module.ManaRecovery).key] = true;
                    moduleFlags[GetMeta(ConcordanceV9Module.ManaPowerGrid).key] = true;
                    moduleFlags[GetMeta(ConcordanceV9Module.NonElectricChains).key] = true;
                    moduleFlags[GetMeta(ConcordanceV9Module.GolemBuilder).key] = true;
                    moduleFlags[GetMeta(ConcordanceV9Module.EvolvingArtifacts).key] = true;
                    moduleFlags[GetMeta(ConcordanceV9Module.DynamicEconomy).key] = true;
                    moduleFlags[GetMeta(ConcordanceV9Module.CrossDLCSynergies).key] = true;
                    manaRecoveryMultiplier = 1.10f;
                    agingRateMultiplier = 1.0f;
                    channelStrainMultiplier = 0.85f;
                    coreRepairCostMultiplier = 0.90f;
                    evolutionPowerMultiplier = 1.15f;
                    enableExperimentalSandboxEvolution = false;
                    break;

                case ConcordanceV9Preset.HardcoreMagic:
                    for (int i = 0; i < Catalog.Length; i++) moduleFlags[Catalog[i].key] = true;
                    manaRecoveryMultiplier = 0.80f;
                    agingRateMultiplier = 1.25f;
                    channelStrainMultiplier = 1.60f;
                    coreRepairCostMultiplier = 1.45f;
                    evolutionPowerMultiplier = 1.0f;
                    enableExperimentalSandboxEvolution = false;
                    break;

                case ConcordanceV9Preset.Sandbox:
                    manaRecoveryMultiplier = 1.80f;
                    agingRateMultiplier = 0.50f;
                    channelStrainMultiplier = 0.25f;
                    coreRepairCostMultiplier = 0.25f;
                    evolutionPowerMultiplier = 1.35f;
                    enableExperimentalSandboxEvolution = true;
                    break;

                case ConcordanceV9Preset.Full:
                case ConcordanceV9Preset.Recommended:
                default:
                    manaRecoveryMultiplier = 1.0f;
                    agingRateMultiplier = 1.0f;
                    channelStrainMultiplier = 1.0f;
                    coreRepairCostMultiplier = 1.0f;
                    evolutionPowerMultiplier = 1.0f;
                    enableExperimentalSandboxEvolution = false;
                    break;
            }
            pendingRestartNotice = true;
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref activePreset, "v9_activePreset", ConcordanceV9Preset.Recommended);
            Scribe_Collections.Look(ref moduleFlags, "v9_moduleFlags", LookMode.Value, LookMode.Value);
            Scribe_Values.Look(ref developerProfiler, "v9_developerProfiler", false);
            Scribe_Values.Look(ref enableExperimentalSandboxEvolution, "v9_sandboxEvo", false);
            Scribe_Values.Look(ref manaRecoveryMultiplier, "v9_manaRecoveryMult", 1.0f);
            Scribe_Values.Look(ref agingRateMultiplier, "v9_agingRateMult", 1.0f);
            Scribe_Values.Look(ref channelStrainMultiplier, "v9_channelStrainMult", 1.0f);
            Scribe_Values.Look(ref coreRepairCostMultiplier, "v9_coreRepairCostMult", 1.0f);
            Scribe_Values.Look(ref evolutionPowerMultiplier, "v9_evolutionPowerMult", 1.0f);
            if (Scribe.mode == LoadSaveMode.PostLoadInit) EnsureDefaults();
        }
    }

    /// <summary>
    /// Versioned V9 GameComponent holding cached colony mage lists, save migration V7/V8 -> V9,
    /// lightweight profiling metrics, and persistent state for Mechanics 01-05.
    /// </summary>
    public class GameComponent_ConcordanceV9 : GameComponent
    {
        public const int CurrentSchemaVersion = 9;
        private const int RareIntervalTicks = 250;

        public static GameComponent_ConcordanceV9 Self => Current.Game?.GetComponent<GameComponent_ConcordanceV9>();

        public int saveSchemaVersion = CurrentSchemaVersion;
        public string lastMigrationNote = "";
        public float collectiveManaPool = 0f;
        public float collectiveManaMax = 0f;

        // Per-pawn persistent dictionaries keyed by thingIDNumber (runtime O(1))
        public Dictionary<int, CoreAnatomyState> anatomies = new Dictionary<int, CoreAnatomyState>();
        public Dictionary<int, CoreEvolutionState> evolutions = new Dictionary<int, CoreEvolutionState>();
        public Dictionary<int, ManaRecoveryPrefs> recoveryPrefs = new Dictionary<int, ManaRecoveryPrefs>();
        public Dictionary<int, MagicalAgingState> agingStates = new Dictionary<int, MagicalAgingState>();

        // Stage 3 (Mechanics 16-20): Education, mentoring, 12 awakening paths, literacy
        public Dictionary<int, AcademyStudentState> academyStates = new Dictionary<int, AcademyStudentState>();
        public Dictionary<int, AwakeningRecord> awakeningRecords = new Dictionary<int, AwakeningRecord>();
        public Dictionary<int, LiteracyState> literacyStates = new Dictionary<int, LiteracyState>();
        public List<MentorPairRecord> mentorPairs = new List<MentorPairRecord>();

        // Stage 4 (Mechanics 06-10): Spellforge modifiers, reactions, evolution, runes, interrupts
        public List<SpellModifierEntry> spellModifiers = new List<SpellModifierEntry>();
        public List<SpellEvolutionEntry> spellEvolutions = new List<SpellEvolutionEntry>();
        public List<RuneProgram> runePrograms = new List<RuneProgram>();
        public HashSet<string> discoveredReactions = new HashSet<string>();
        public Dictionary<int, int> interruptCountByPawn = new Dictionary<int, int>();

        // Stage 5 (Mechanics 11-15): Duels, Domains, Formations, Interception, Surrender
        public ActiveDuelRecord activeDuel;
        public Dictionary<int, int> duelWinsByPawn = new Dictionary<int, int>();
        public CombatFormationKind activeFormation = CombatFormationKind.None;
        public HashSet<int> interceptDisabledIds = new HashSet<int>();
        public int interceptionsTotal = 0;
        public int surrendersAcceptedTotal = 0;

        // Stage 6 (Mechanics 21-25): Mana grid, non-electric chains, golems, evolving artifacts, economy
        public float manaGridEnergy = 40f;
        public float manaGridCapacity = 100f;
        public int chainRunsTotal = 0;
        public List<GolemUnitRecord> golems = new List<GolemUnitRecord>();
        public List<ArtifactEvolutionRecord> evolvingArtifacts = new List<ArtifactEvolutionRecord>();
        public float[] marketMultipliers = { 1.0f, 1.0f, 1.0f, 1.0f };
        public int economyUpdatedTick = -99999;
        public int economyContractsDone = 0;

        // Stage 7 (Mechanics 26, 28, 30): World mana flows, animal evolution, expeditions
        public List<WorldManaFlowNode> worldManaFlows = new List<WorldManaFlowNode>();
        public int worldFlowsDriftTick = -99999;
        public List<AnimalArcaneRecord> animalEvolutions = new List<AnimalArcaneRecord>();
        public ActiveExpeditionRecord activeExpedition;
        public int expeditionsCompleted = 0;

        // Stage 8 (Mechanics 31-35): Council 6 factions, laws, investigations, secret societies, world factions
        public float[] councilFactionReps = new float[6];
        public int activeLawsMask = 0;
        public ActiveInvestigationRecord activeInvestigation;
        public int casesClosedTotal = 0;
        public SecretSocietyKind joinedSociety = SecretSocietyKind.None;
        public int societyReputation = 0;
        public List<WorldFactionPowerRecord> worldFactionPowers = new List<WorldFactionPowerRecord>();
        public int worldFactionsSimTick = -99999;

        // Stage 9 (Mechanics 36, 38, 39): Personality, shared dreams, persistent familiars
        public List<MagicPersonalityRecord> personalities = new List<MagicPersonalityRecord>();
        public int sharedDreamsTotal = 0;
        public SharedDreamKind lastSharedDream = SharedDreamKind.AstralCommons;
        public List<FamiliarRecord> familiars = new List<FamiliarRecord>();

        // Stage 10 (Mechanics 41-45): Pocket dimensions, living buildings, 10 rooms, transit, mobile citadel
        public List<PocketDimensionRecord> pocketDimensions = new List<PocketDimensionRecord>();
        public float livingBuildingResonance = 0f;
        public int livingBuildingLevel = 1;
        public int consecratedRoomsMask = 0;
        public int arcaneTransitsTotal = 0;
        public bool mobileCitadelActive = false;
        public float mobileCitadelCharge = 20f;
        public int mobileCitadelTier = 1;

        // Stage 11 (Mechanics 46-50): Experimental science, unknown relics, custom school, megaprojects, endings
        public int experimentsSucceeded = 0;
        public List<UnknownRelicRecord> unknownRelics = new List<UnknownRelicRecord>();
        public int decodedRelicsTotal = 0;
        public bool customSchoolFounded = false;
        public CustomSchoolFocus customSchoolFocus = CustomSchoolFocus.Resonance;
        public int customSchoolRank = 0;
        public int[] megaprojectProgress = new int[10];
        public CampaignEndingKind proclaimedEnding = CampaignEndingKind.ConcordanceAge;
        public bool endingProclaimed = false;

        // Stage 12: 10 doctrines + hybrids + 20 professions
        public ColonyDoctrineKind primaryDoctrine = ColonyDoctrineKind.None;
        public ColonyDoctrineKind secondaryDoctrine = ColonyDoctrineKind.None;
        public List<PawnProfessionRecord> pawnProfessions = new List<PawnProfessionRecord>();

        // Explicit flat list serialization avoids Dictionary<K, Deep> Scribe edge cases across RimWorld versions
        private List<PawnV9Record> savedRecords;
        private List<PawnV9EduRecord> savedEduRecords;

        // Runtime-only cache & profiler
        private readonly List<Pawn> cachedMages = new List<Pawn>();
        private int cacheRefreshTick = -99999;
        private int rareTickCounter;
        private int pruneCounter;

        public double LastTickMs { get; private set; }
        public double MaxTickMs { get; private set; }
        public int TotalRareTicks { get; private set; }
        public int PrunedRecordsTotal { get; private set; }
        public int CachedMageCount => cachedMages.Count;

        public GameComponent_ConcordanceV9(Game game) { }

        public static ConcordanceV9Settings V9Settings
        {
            get
            {
                var s = ConcordanceMod.Settings;
                if (s == null) return null;
                if (s.v9 == null) s.v9 = new ConcordanceV9Settings();
                return s.v9;
            }
        }

        public static bool IsActive(ConcordanceV9Module module)
        {
            var cfg = V9Settings;
            return cfg != null && cfg.IsModuleActive(module);
        }

        public override void LoadedGame()
        {
            base.LoadedGame();
            EnsureMigration();
            InvalidateMageCache();
        }

        public override void StartedNewGame()
        {
            base.StartedNewGame();
            saveSchemaVersion = CurrentSchemaVersion;
            lastMigrationNote = "MOC_V9_Migration_Fresh".Translate();
            InvalidateMageCache();
        }

        private void EnsureMigration()
        {
            if (anatomies == null) anatomies = new Dictionary<int, CoreAnatomyState>();
            if (evolutions == null) evolutions = new Dictionary<int, CoreEvolutionState>();
            if (recoveryPrefs == null) recoveryPrefs = new Dictionary<int, ManaRecoveryPrefs>();
            if (agingStates == null) agingStates = new Dictionary<int, MagicalAgingState>();
            if (academyStates == null) academyStates = new Dictionary<int, AcademyStudentState>();
            if (awakeningRecords == null) awakeningRecords = new Dictionary<int, AwakeningRecord>();
            if (literacyStates == null) literacyStates = new Dictionary<int, LiteracyState>();
            if (mentorPairs == null) mentorPairs = new List<MentorPairRecord>();
            if (spellModifiers == null) spellModifiers = new List<SpellModifierEntry>();
            if (spellEvolutions == null) spellEvolutions = new List<SpellEvolutionEntry>();
            if (runePrograms == null) runePrograms = new List<RuneProgram>();
            if (discoveredReactions == null) discoveredReactions = new HashSet<string>();
            if (interruptCountByPawn == null) interruptCountByPawn = new Dictionary<int, int>();
            if (duelWinsByPawn == null) duelWinsByPawn = new Dictionary<int, int>();
            if (interceptDisabledIds == null) interceptDisabledIds = new HashSet<int>();
            if (golems == null) golems = new List<GolemUnitRecord>();
            if (evolvingArtifacts == null) evolvingArtifacts = new List<ArtifactEvolutionRecord>();
            if (marketMultipliers == null || marketMultipliers.Length < 4)
                marketMultipliers = new[] { 1.0f, 1.0f, 1.0f, 1.0f };
            if (worldManaFlows == null) worldManaFlows = new List<WorldManaFlowNode>();
            if (animalEvolutions == null) animalEvolutions = new List<AnimalArcaneRecord>();
            if (councilFactionReps == null || councilFactionReps.Length < 6) councilFactionReps = new float[6];
            if (worldFactionPowers == null) worldFactionPowers = new List<WorldFactionPowerRecord>();
            if (personalities == null) personalities = new List<MagicPersonalityRecord>();
            if (familiars == null) familiars = new List<FamiliarRecord>();
            if (pocketDimensions == null) pocketDimensions = new List<PocketDimensionRecord>();
            if (unknownRelics == null) unknownRelics = new List<UnknownRelicRecord>();
            if (megaprojectProgress == null || megaprojectProgress.Length < 10) megaprojectProgress = new int[10];
            if (pawnProfessions == null) pawnProfessions = new List<PawnProfessionRecord>();

            if (saveSchemaVersion < CurrentSchemaVersion)
            {
                int prev = saveSchemaVersion;
                saveSchemaVersion = CurrentSchemaVersion;
                lastMigrationNote = "MOC_V9_Migration_Upgraded".Translate(prev, CurrentSchemaVersion);
                Log.Message(ConcordanceMod.LogPrefix + " " + lastMigrationNote);
            }
        }

        public void InvalidateMageCache()
        {
            cacheRefreshTick = -99999;
        }

        /// <summary>Returns cached free-colonist mages (refreshed at most once per RareIntervalTicks).</summary>
        public List<Pawn> GetColonyMagesCached(bool force = false)
        {
            int now = Find.TickManager?.TicksGame ?? 0;
            if (!force && now - cacheRefreshTick < RareIntervalTicks && cachedMages.Count > 0)
                return cachedMages;

            cachedMages.Clear();
            var pawns = PawnsFinder.AllMaps_FreeColonistsSpawned;
            if (pawns != null)
            {
                for (int i = 0; i < pawns.Count; i++)
                {
                    Pawn p = pawns[i];
                    if (p == null || p.Dead || p.Destroyed) continue;
                    var core = p.TryGetComp<CompManaCore>();
                    if (core != null && core.IsMage) cachedMages.Add(p);
                }
            }
            cacheRefreshTick = now;
            return cachedMages;
        }

        public CoreAnatomyState GetOrCreateAnatomy(Pawn p)
        {
            if (p == null) return null;
            if (!anatomies.TryGetValue(p.thingIDNumber, out var st) || st == null)
            {
                st = new CoreAnatomyState();
                anatomies[p.thingIDNumber] = st;
            }
            return st;
        }

        public CoreEvolutionState GetOrCreateEvolution(Pawn p)
        {
            if (p == null) return null;
            if (!evolutions.TryGetValue(p.thingIDNumber, out var st) || st == null)
            {
                st = new CoreEvolutionState();
                evolutions[p.thingIDNumber] = st;
            }
            return st;
        }

        public ManaRecoveryPrefs GetOrCreateRecovery(Pawn p)
        {
            if (p == null) return null;
            if (!recoveryPrefs.TryGetValue(p.thingIDNumber, out var st) || st == null)
            {
                st = new ManaRecoveryPrefs();
                recoveryPrefs[p.thingIDNumber] = st;
            }
            return st;
        }

        public MagicalAgingState GetOrCreateAging(Pawn p)
        {
            if (p == null) return null;
            if (!agingStates.TryGetValue(p.thingIDNumber, out var st) || st == null)
            {
                st = new MagicalAgingState();
                agingStates[p.thingIDNumber] = st;
            }
            return st;
        }

        public AcademyStudentState GetOrCreateAcademy(Pawn p)
        {
            if (p == null) return null;
            if (!academyStates.TryGetValue(p.thingIDNumber, out var st) || st == null)
            {
                st = new AcademyStudentState();
                academyStates[p.thingIDNumber] = st;
            }
            return st;
        }

        public AwakeningRecord GetOrCreateAwakening(Pawn p)
        {
            if (p == null) return null;
            if (!awakeningRecords.TryGetValue(p.thingIDNumber, out var st) || st == null)
            {
                st = new AwakeningRecord();
                awakeningRecords[p.thingIDNumber] = st;
            }
            return st;
        }

        public LiteracyState GetOrCreateLiteracy(Pawn p)
        {
            if (p == null) return null;
            if (!literacyStates.TryGetValue(p.thingIDNumber, out var st) || st == null)
            {
                st = new LiteracyState();
                literacyStates[p.thingIDNumber] = st;
            }
            return st;
        }

        public override void GameComponentTick()
        {
            rareTickCounter++;
            if (rareTickCounter < RareIntervalTicks) return;
            rareTickCounter = 0;

            var cfg = V9Settings;
            if (cfg == null) return;

            bool profile = cfg.developerProfiler;
            Stopwatch sw = profile ? Stopwatch.StartNew() : null;

            List<Pawn> mages = GetColonyMagesCached(true);
            ConcordanceV9CoreMechanics.ProcessRareTick(this, cfg, mages, RareIntervalTicks);
            ConcordanceV9EducationAndHeredity.ProcessRareTick(this, cfg, mages, RareIntervalTicks);
            ConcordanceV9MagicCraft.ProcessRareTick(this, cfg, mages, RareIntervalTicks);
            ConcordanceV9Combat.ProcessRareTick(this, cfg, mages, RareIntervalTicks);
            ConcordanceV9Industry.ProcessRareTick(this, cfg, mages, RareIntervalTicks);
            ConcordanceV9World.ProcessRareTick(this, cfg, mages, RareIntervalTicks);
            ConcordanceV9Politics.ProcessRareTick(this, cfg, mages, RareIntervalTicks);
            ConcordanceV9Life.ProcessRareTick(this, cfg, mages, RareIntervalTicks);
            ConcordanceV9Spaces.ProcessRareTick(this, cfg, mages, RareIntervalTicks);
            ConcordanceV9Endgame.ProcessRareTick(this, cfg, mages, RareIntervalTicks);
            ConcordanceV9Society.ProcessRareTick(this, cfg, mages, RareIntervalTicks);

            pruneCounter++;
            if (pruneCounter >= 24) // ~1 in-game hour cleanup
            {
                pruneCounter = 0;
                PruneOrphanedRecords();
            }

            TotalRareTicks++;
            if (sw != null)
            {
                sw.Stop();
                LastTickMs = sw.Elapsed.TotalMilliseconds;
                if (LastTickMs > MaxTickMs) MaxTickMs = LastTickMs;
            }
        }

        public void PruneOrphanedRecords()
        {
            var alive = new HashSet<int>();
            var maps = Find.Maps;
            if (maps != null)
            {
                for (int m = 0; m < maps.Count; m++)
                {
                    var list = maps[m].mapPawns.AllPawns;
                    for (int i = 0; i < list.Count; i++)
                    {
                        Pawn p = list[i];
                        if (p != null && !p.Dead && !p.Destroyed) alive.Add(p.thingIDNumber);
                    }
                }
            }
            if (Find.WorldPawns != null)
            {
                var wp = Find.WorldPawns.AllPawnsAlive;
                for (int i = 0; i < wp.Count; i++)
                {
                    if (wp[i] != null) alive.Add(wp[i].thingIDNumber);
                }
            }

            PrunedRecordsTotal += PruneDict(anatomies, alive);
            PrunedRecordsTotal += PruneDict(evolutions, alive);
            PrunedRecordsTotal += PruneDict(recoveryPrefs, alive);
            PrunedRecordsTotal += PruneDict(agingStates, alive);
            PrunedRecordsTotal += PruneDict(academyStates, alive);
            PrunedRecordsTotal += PruneDict(awakeningRecords, alive);
            PrunedRecordsTotal += PruneDict(literacyStates, alive);
            PrunedRecordsTotal += PruneDict(interruptCountByPawn, alive);
            PrunedRecordsTotal += PruneDict(duelWinsByPawn, alive);
            if (spellEvolutions != null)
            {
                for (int i = spellEvolutions.Count - 1; i >= 0; i--)
                {
                    if (spellEvolutions[i] == null || !alive.Contains(spellEvolutions[i].pawnId))
                    {
                        spellEvolutions.RemoveAt(i);
                        PrunedRecordsTotal++;
                    }
                }
            }
            if (mentorPairs != null)
            {
                for (int i = mentorPairs.Count - 1; i >= 0; i--)
                {
                    var mp = mentorPairs[i];
                    if (mp == null || !alive.Contains(mp.mentorId) || !alive.Contains(mp.apprenticeId))
                    {
                        mentorPairs.RemoveAt(i);
                        PrunedRecordsTotal++;
                    }
                }
            }
            if (personalities != null)
            {
                for (int i = personalities.Count - 1; i >= 0; i--)
                {
                    if (personalities[i] == null || !alive.Contains(personalities[i].pawnId))
                    {
                        personalities.RemoveAt(i);
                        PrunedRecordsTotal++;
                    }
                }
            }
            if (familiars != null)
            {
                for (int i = familiars.Count - 1; i >= 0; i--)
                {
                    if (familiars[i] == null || !alive.Contains(familiars[i].ownerPawnId))
                    {
                        familiars.RemoveAt(i);
                        PrunedRecordsTotal++;
                    }
                }
            }
            if (pawnProfessions != null)
            {
                for (int i = pawnProfessions.Count - 1; i >= 0; i--)
                {
                    if (pawnProfessions[i] == null || !alive.Contains(pawnProfessions[i].pawnId))
                    {
                        pawnProfessions.RemoveAt(i);
                        PrunedRecordsTotal++;
                    }
                }
            }
        }

        private static int PruneDict<T>(Dictionary<int, T> dict, HashSet<int> alive)
        {
            if (dict == null || dict.Count == 0) return 0;
            List<int> deadKeys = null;
            foreach (var kv in dict)
            {
                if (!alive.Contains(kv.Key))
                {
                    if (deadKeys == null) deadKeys = new List<int>();
                    deadKeys.Add(kv.Key);
                }
            }
            if (deadKeys == null) return 0;
            for (int i = 0; i < deadKeys.Count; i++) dict.Remove(deadKeys[i]);
            return deadKeys.Count;
        }

        public override void ExposeData()
        {
            base.ExposeData();
            Scribe_Values.Look(ref saveSchemaVersion, "v9_schemaVersion", 0);
            Scribe_Values.Look(ref lastMigrationNote, "v9_lastMigrationNote", "");
            Scribe_Values.Look(ref collectiveManaPool, "v9_collectiveManaPool", 0f);
            Scribe_Values.Look(ref collectiveManaMax, "v9_collectiveManaMax", 0f);

            if (Scribe.mode == LoadSaveMode.Saving)
            {
                savedRecords = BuildRecordList();
                savedEduRecords = BuildEduRecordList();
            }
            Scribe_Collections.Look(ref savedRecords, "v9_pawnRecords", LookMode.Deep);
            Scribe_Collections.Look(ref savedEduRecords, "v9_eduRecords", LookMode.Deep);
            Scribe_Collections.Look(ref mentorPairs, "v9_mentorPairs", LookMode.Deep);
            Scribe_Collections.Look(ref spellModifiers, "v9_spellModifiers", LookMode.Deep);
            Scribe_Collections.Look(ref spellEvolutions, "v9_spellEvolutions", LookMode.Deep);
            Scribe_Collections.Look(ref runePrograms, "v9_runePrograms", LookMode.Deep);
            Scribe_Collections.Look(ref discoveredReactions, "v9_discoveredReactions", LookMode.Value);
            Scribe_Collections.Look(ref interruptCountByPawn, "v9_interruptCounts", LookMode.Value, LookMode.Value);
            Scribe_Deep.Look(ref activeDuel, "v9_activeDuel");
            Scribe_Collections.Look(ref duelWinsByPawn, "v9_duelWins", LookMode.Value, LookMode.Value);
            Scribe_Values.Look(ref activeFormation, "v9_activeFormation", CombatFormationKind.None);
            Scribe_Collections.Look(ref interceptDisabledIds, "v9_interceptDisabledIds", LookMode.Value);
            Scribe_Values.Look(ref interceptionsTotal, "v9_interceptionsTotal", 0);
            Scribe_Values.Look(ref surrendersAcceptedTotal, "v9_surrendersAcceptedTotal", 0);
            Scribe_Values.Look(ref manaGridEnergy, "v9_manaGridEnergy", 40f);
            Scribe_Values.Look(ref manaGridCapacity, "v9_manaGridCapacity", 100f);
            Scribe_Values.Look(ref chainRunsTotal, "v9_chainRunsTotal", 0);
            Scribe_Collections.Look(ref golems, "v9_golems", LookMode.Deep);
            Scribe_Collections.Look(ref evolvingArtifacts, "v9_evolvingArtifacts", LookMode.Deep);
            Scribe_Values.Look(ref economyUpdatedTick, "v9_economyUpdatedTick", -99999);
            Scribe_Values.Look(ref economyContractsDone, "v9_economyContractsDone", 0);
            if (marketMultipliers == null || marketMultipliers.Length < 4) marketMultipliers = new[] { 1.0f, 1.0f, 1.0f, 1.0f };
            for (int i = 0; i < 4; i++)
                Scribe_Values.Look(ref marketMultipliers[i], "v9_mkt_" + i, 1.0f);
            Scribe_Collections.Look(ref worldManaFlows, "v9_worldManaFlows", LookMode.Deep);
            Scribe_Values.Look(ref worldFlowsDriftTick, "v9_worldFlowsDriftTick", -99999);
            Scribe_Collections.Look(ref animalEvolutions, "v9_animalEvolutions", LookMode.Deep);
            Scribe_Deep.Look(ref activeExpedition, "v9_activeExpedition");
            Scribe_Values.Look(ref expeditionsCompleted, "v9_expeditionsCompleted", 0);
            if (councilFactionReps == null || councilFactionReps.Length < 6) councilFactionReps = new float[6];
            for (int i = 0; i < 6; i++)
                Scribe_Values.Look(ref councilFactionReps[i], "v9_cfac_" + i, 0f);
            Scribe_Values.Look(ref activeLawsMask, "v9_activeLawsMask", 0);
            Scribe_Deep.Look(ref activeInvestigation, "v9_activeInvestigation");
            Scribe_Values.Look(ref casesClosedTotal, "v9_casesClosedTotal", 0);
            Scribe_Values.Look(ref joinedSociety, "v9_joinedSociety", SecretSocietyKind.None);
            Scribe_Values.Look(ref societyReputation, "v9_societyReputation", 0);
            Scribe_Collections.Look(ref worldFactionPowers, "v9_worldFactionPowers", LookMode.Deep);
            Scribe_Values.Look(ref worldFactionsSimTick, "v9_worldFactionsSimTick", -99999);
            Scribe_Collections.Look(ref personalities, "v9_personalities", LookMode.Deep);
            Scribe_Values.Look(ref sharedDreamsTotal, "v9_sharedDreamsTotal", 0);
            Scribe_Values.Look(ref lastSharedDream, "v9_lastSharedDream", SharedDreamKind.AstralCommons);
            Scribe_Collections.Look(ref familiars, "v9_familiars", LookMode.Deep);
            Scribe_Collections.Look(ref pocketDimensions, "v9_pocketDimensions", LookMode.Deep);
            Scribe_Values.Look(ref livingBuildingResonance, "v9_livingResonance", 0f);
            Scribe_Values.Look(ref livingBuildingLevel, "v9_livingLevel", 1);
            Scribe_Values.Look(ref consecratedRoomsMask, "v9_consecratedRoomsMask", 0);
            Scribe_Values.Look(ref arcaneTransitsTotal, "v9_arcaneTransitsTotal", 0);
            Scribe_Values.Look(ref mobileCitadelActive, "v9_mobileCitadelActive", false);
            Scribe_Values.Look(ref mobileCitadelCharge, "v9_mobileCitadelCharge", 20f);
            Scribe_Values.Look(ref mobileCitadelTier, "v9_mobileCitadelTier", 1);
            Scribe_Values.Look(ref experimentsSucceeded, "v9_experimentsSucceeded", 0);
            Scribe_Collections.Look(ref unknownRelics, "v9_unknownRelics", LookMode.Deep);
            Scribe_Values.Look(ref decodedRelicsTotal, "v9_decodedRelicsTotal", 0);
            Scribe_Values.Look(ref customSchoolFounded, "v9_customSchoolFounded", false);
            Scribe_Values.Look(ref customSchoolFocus, "v9_customSchoolFocus", CustomSchoolFocus.Resonance);
            Scribe_Values.Look(ref customSchoolRank, "v9_customSchoolRank", 0);
            if (megaprojectProgress == null || megaprojectProgress.Length < 10) megaprojectProgress = new int[10];
            for (int i = 0; i < 10; i++)
                Scribe_Values.Look(ref megaprojectProgress[i], "v9_mega_" + i, 0);
            Scribe_Values.Look(ref proclaimedEnding, "v9_proclaimedEnding", CampaignEndingKind.ConcordanceAge);
            Scribe_Values.Look(ref endingProclaimed, "v9_endingProclaimed", false);
            Scribe_Values.Look(ref primaryDoctrine, "v9_primaryDoctrine", ColonyDoctrineKind.None);
            Scribe_Values.Look(ref secondaryDoctrine, "v9_secondaryDoctrine", ColonyDoctrineKind.None);
            Scribe_Collections.Look(ref pawnProfessions, "v9_pawnProfessions", LookMode.Deep);

            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                LoadFromRecordList(savedRecords);
                LoadFromEduRecordList(savedEduRecords);
                savedRecords = null;
                savedEduRecords = null;
                EnsureMigration();
            }
        }

        private List<PawnV9EduRecord> BuildEduRecordList()
        {
            var ids = new HashSet<int>();
            foreach (var k in academyStates.Keys) ids.Add(k);
            foreach (var k in awakeningRecords.Keys) ids.Add(k);
            foreach (var k in literacyStates.Keys) ids.Add(k);

            var list = new List<PawnV9EduRecord>(ids.Count);
            foreach (int id in ids)
            {
                var rec = new PawnV9EduRecord { pawnId = id };
                academyStates.TryGetValue(id, out rec.academy);
                awakeningRecords.TryGetValue(id, out rec.awakening);
                literacyStates.TryGetValue(id, out rec.literacy);
                list.Add(rec);
            }
            return list;
        }

        private void LoadFromEduRecordList(List<PawnV9EduRecord> list)
        {
            academyStates = new Dictionary<int, AcademyStudentState>();
            awakeningRecords = new Dictionary<int, AwakeningRecord>();
            literacyStates = new Dictionary<int, LiteracyState>();
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r == null) continue;
                if (r.academy != null) academyStates[r.pawnId] = r.academy;
                if (r.awakening != null) awakeningRecords[r.pawnId] = r.awakening;
                if (r.literacy != null) literacyStates[r.pawnId] = r.literacy;
            }
        }

        private List<PawnV9Record> BuildRecordList()
        {
            var ids = new HashSet<int>();
            foreach (var k in anatomies.Keys) ids.Add(k);
            foreach (var k in evolutions.Keys) ids.Add(k);
            foreach (var k in recoveryPrefs.Keys) ids.Add(k);
            foreach (var k in agingStates.Keys) ids.Add(k);

            var list = new List<PawnV9Record>(ids.Count);
            foreach (int id in ids)
            {
                var rec = new PawnV9Record { pawnId = id };
                anatomies.TryGetValue(id, out rec.anatomy);
                evolutions.TryGetValue(id, out rec.evolution);
                recoveryPrefs.TryGetValue(id, out rec.recovery);
                agingStates.TryGetValue(id, out rec.aging);
                list.Add(rec);
            }
            return list;
        }

        private void LoadFromRecordList(List<PawnV9Record> list)
        {
            anatomies = new Dictionary<int, CoreAnatomyState>();
            evolutions = new Dictionary<int, CoreEvolutionState>();
            recoveryPrefs = new Dictionary<int, ManaRecoveryPrefs>();
            agingStates = new Dictionary<int, MagicalAgingState>();
            if (list == null) return;
            for (int i = 0; i < list.Count; i++)
            {
                var r = list[i];
                if (r == null) continue;
                if (r.anatomy != null) anatomies[r.pawnId] = r.anatomy;
                if (r.evolution != null) evolutions[r.pawnId] = r.evolution;
                if (r.recovery != null) recoveryPrefs[r.pawnId] = r.recovery;
                if (r.aging != null) agingStates[r.pawnId] = r.aging;
            }
        }
    }

    public class PawnV9Record : IExposable
    {
        public int pawnId;
        public CoreAnatomyState anatomy;
        public CoreEvolutionState evolution;
        public ManaRecoveryPrefs recovery;
        public MagicalAgingState aging;

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnId, "pawnId", -1);
            Scribe_Deep.Look(ref anatomy, "anatomy");
            Scribe_Deep.Look(ref evolution, "evolution");
            Scribe_Deep.Look(ref recovery, "recovery");
            Scribe_Deep.Look(ref aging, "aging");
        }
    }
}
