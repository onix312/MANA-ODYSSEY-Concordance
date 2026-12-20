using System;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    public class ConcordanceSettings : ModSettings
    {
        // Core & Council settings
        public bool enableGrimoireScroll = true;
        public float illegalStarMultiplier = 1.0f;
        public float nonLethalSedatePower = 1.0f;
        public bool contrabandHoodReducesHeat = true;
        public float contrabandHoodFactor = 0.55f;
        public float abyssalDebtDays = 15f;
        public bool allowLegalAwakeningDiscount = true;

        // V4 Balance sliders (#14)
        public float recoilSeverityMultiplier = 1.0f;
        public float divergentChanceMultiplier = 1.0f;
        public float eventFrequencyMultiplier = 1.0f;
        public bool enableSmartMagicAI = true;
        public bool enableSmartGeneralAI = true;
        public bool showResolveBarsOverhead = true;
        public bool enableCrossSchoolCombos = true;
        public bool enableSandboxTab = false; // #99 off by default!
        public bool enableGroundCorruption = true;
        public bool enableAutoNightWatch = true;

        // V9.0 "Age of Magic" modular settings (38 categories + 9 presets)
        public ConcordanceV9Settings v9 = new ConcordanceV9Settings();

        public override void ExposeData()
        {
            Scribe_Values.Look(ref enableGrimoireScroll, "enableGrimoireScroll", true);
            Scribe_Values.Look(ref illegalStarMultiplier, "illegalStarMultiplier", 1.0f);
            Scribe_Values.Look(ref nonLethalSedatePower, "nonLethalSedatePower", 1.0f);
            Scribe_Values.Look(ref contrabandHoodReducesHeat, "contrabandHoodReducesHeat", true);
            Scribe_Values.Look(ref contrabandHoodFactor, "contrabandHoodFactor", 0.55f);
            Scribe_Values.Look(ref abyssalDebtDays, "abyssalDebtDays", 15f);
            Scribe_Values.Look(ref allowLegalAwakeningDiscount, "allowLegalAwakeningDiscount", true);

            Scribe_Values.Look(ref recoilSeverityMultiplier, "recoilSeverityMultiplier", 1.0f);
            Scribe_Values.Look(ref divergentChanceMultiplier, "divergentChanceMultiplier", 1.0f);
            Scribe_Values.Look(ref eventFrequencyMultiplier, "eventFrequencyMultiplier", 1.0f);
            Scribe_Values.Look(ref enableSmartMagicAI, "enableSmartMagicAI", true);
            Scribe_Values.Look(ref enableSmartGeneralAI, "enableSmartGeneralAI", true);
            Scribe_Values.Look(ref showResolveBarsOverhead, "showResolveBarsOverhead", true);
            Scribe_Values.Look(ref enableCrossSchoolCombos, "enableCrossSchoolCombos", true);
            Scribe_Values.Look(ref enableSandboxTab, "enableSandboxTab", false);
            Scribe_Values.Look(ref enableGroundCorruption, "enableGroundCorruption", true);
            Scribe_Values.Look(ref enableAutoNightWatch, "enableAutoNightWatch", true);
            Scribe_Deep.Look(ref v9, "v9");
            if (Scribe.mode == LoadSaveMode.PostLoadInit && v9 == null) v9 = new ConcordanceV9Settings();
        }
    }

    public class ConcordanceMod : Mod
    {
        public const string LogPrefix = "[ManaOdyssey: Concordance]";
        public static ModContentPack Pack { get; private set; }
        public static ConcordanceSettings Settings { get; private set; }
        private Vector2 scrollPos;

        public ConcordanceMod(ModContentPack content) : base(content)
        {
            Pack = content;
            Settings = GetSettings<ConcordanceSettings>();
        }

        public override string SettingsCategory() => "MOC_Settings_Category".Translate();

        public override void DoSettingsWindowContents(Rect inRect)
        {
            Rect viewRect = new Rect(0f, 0f, inRect.width - 20f, 750f);
            Widgets.BeginScrollView(inRect, ref scrollPos, viewRect);
            Listing_Standard listing = new Listing_Standard();
            listing.Begin(viewRect);

            if (Settings.v9 == null) Settings.v9 = new ConcordanceV9Settings();
            if (listing.ButtonText("MOC_V9_OpenSettingsButton".Translate(Settings.v9.CountEnabled(), ConcordanceV9Settings.Catalog.Length)))
            {
                Find.WindowStack.Add(new Dialog_ConcordanceV9Modules(Settings.v9));
            }
            listing.GapLine(8f);

            listing.CheckboxLabeled("MOC_Settings_GrimoireScroll".Translate(), ref Settings.enableGrimoireScroll,
                "MOC_Settings_GrimoireScroll_Desc".Translate());
            listing.CheckboxLabeled("MOC_Settings_ContrabandHood".Translate(), ref Settings.contrabandHoodReducesHeat,
                "MOC_Settings_ContrabandHood_Desc".Translate());
            listing.CheckboxLabeled("MOC_Settings_LegalDiscount".Translate(), ref Settings.allowLegalAwakeningDiscount,
                "MOC_Settings_LegalDiscount_Desc".Translate());

            listing.GapLine(8f);
            listing.CheckboxLabeled("MOC_Settings_SmartMagicAI".Translate(), ref Settings.enableSmartMagicAI,
                "MOC_Settings_SmartMagicAI_Desc".Translate());
            listing.CheckboxLabeled("MOC_Settings_SmartGeneralAI".Translate(), ref Settings.enableSmartGeneralAI,
                "MOC_Settings_SmartGeneralAI_Desc".Translate());
            listing.CheckboxLabeled("MOC_Settings_AutoNightWatch".Translate(), ref Settings.enableAutoNightWatch,
                "MOC_Settings_AutoNightWatch_Desc".Translate());
            listing.CheckboxLabeled("MOC_Settings_ResolveBars".Translate(), ref Settings.showResolveBarsOverhead,
                "MOC_Settings_ResolveBars_Desc".Translate());
            listing.CheckboxLabeled("MOC_Settings_Combos".Translate(), ref Settings.enableCrossSchoolCombos,
                "MOC_Settings_Combos_Desc".Translate());
            listing.CheckboxLabeled("MOC_Settings_Corruption".Translate(), ref Settings.enableGroundCorruption,
                "MOC_Settings_Corruption_Desc".Translate());
            listing.CheckboxLabeled("MOC_Settings_Sandbox".Translate(), ref Settings.enableSandboxTab,
                "MOC_Settings_Sandbox_Desc".Translate());

            listing.GapLine(10f);
            listing.Label("MOC_Settings_StarMult".Translate(Settings.illegalStarMultiplier.ToString("0.00")));
            Settings.illegalStarMultiplier = Mathf.Clamp(listing.Slider(Settings.illegalStarMultiplier, 0.25f, 3.0f), 0.25f, 3.0f);

            listing.Label("MOC_Settings_RecoilMult".Translate(Settings.recoilSeverityMultiplier.ToString("0.00")));
            Settings.recoilSeverityMultiplier = Mathf.Clamp(listing.Slider(Settings.recoilSeverityMultiplier, 0.2f, 2.5f), 0.2f, 2.5f);

            listing.Label("MOC_Settings_DivergentMult".Translate(Settings.divergentChanceMultiplier.ToString("0.00")));
            Settings.divergentChanceMultiplier = Mathf.Clamp(listing.Slider(Settings.divergentChanceMultiplier, 0.25f, 4.0f), 0.25f, 4.0f);

            listing.Label("MOC_Settings_EventMult".Translate(Settings.eventFrequencyMultiplier.ToString("0.00")));
            Settings.eventFrequencyMultiplier = Mathf.Clamp(listing.Slider(Settings.eventFrequencyMultiplier, 0.25f, 3.0f), 0.25f, 3.0f);

            listing.Label("MOC_Settings_SedatePower".Translate(Settings.nonLethalSedatePower.ToString("0.00")));
            Settings.nonLethalSedatePower = Mathf.Clamp(listing.Slider(Settings.nonLethalSedatePower, 0.5f, 2.0f), 0.5f, 2.0f);

            listing.Label("MOC_Settings_HoodFactor".Translate(Settings.contrabandHoodFactor.ToString("P0")));
            Settings.contrabandHoodFactor = Mathf.Clamp(listing.Slider(Settings.contrabandHoodFactor, 0.2f, 0.9f), 0.2f, 0.9f);

            listing.Label("MOC_Settings_AbyssalDebtDays".Translate(Settings.abyssalDebtDays.ToString("0")));
            Settings.abyssalDebtDays = Mathf.Clamp(listing.Slider(Settings.abyssalDebtDays, 5f, 30f), 5f, 30f);

            listing.End();
            Widgets.EndScrollView();
        }
    }
}
