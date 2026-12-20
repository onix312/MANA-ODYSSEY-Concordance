using System;
using System.Collections.Generic;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    /// <summary>Adaptive V9.0 "Age of Magic" control center (supports 1366x768 to 2560x1440, 100% Keyed RU/EN).</summary>
    public class Window_ConcordanceV9 : Window
    {
        private int activeTab = 0;
        private int selectedPawnId = -1;
        private string searchFilter = "";
        private Vector2 leftScroll;
        private Vector2 rightScroll;

        public override Vector2 InitialSize =>
            new Vector2(Mathf.Min(1120f, UI.screenWidth - 40f), Mathf.Min(740f, UI.screenHeight - 60f));

        public Window_ConcordanceV9()
        {
            forcePause = false;
            doCloseX = true;
            closeOnClickedOutside = false;
            absorbInputAroundWindow = false;
            resizeable = true;
            draggable = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            var cfg = GameComponent_ConcordanceV9.V9Settings;
            if (gc == null || cfg == null)
            {
                Widgets.Label(inRect, "MOC_V9_UI_NoGame".Translate());
                return;
            }

            // Header
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 230f, 32f), "MOC_V9_UI_Title".Translate());
            Text.Font = GameFont.Small;

            string presetBadge = "MOC_V9_Preset_Badge".Translate(("MOC_V9_Preset_" + cfg.activePreset).Translate());
            if (Widgets.ButtonText(new Rect(inRect.xMax - 220f, inRect.y + 2f, 218f, 28f), presetBadge))
            {
                OpenPresetFloatMenu(cfg);
            }

            // Navigation tabs — clean 2x6 grid so long RU labels never clip on 1366x768
            string[] tabLabels =
            {
                "MOC_V9_Tab_Anatomy".Translate(),
                "MOC_V9_Tab_Evolution".Translate(),
                "MOC_V9_Tab_ChannelsRecoveryAge".Translate(),
                "MOC_V9_Tab_EduHeredity".Translate(),
                "MOC_V9_Tab_MagicCraft".Translate(),
                "MOC_V9_Tab_Combat".Translate(),
                "MOC_V9_Tab_Industry".Translate(),
                "MOC_V9_Tab_WorldPolitics".Translate(),
                "MOC_V9_Tab_LifeSpaces".Translate(),
                "MOC_V9_Tab_EndgameSociety".Translate(),
                "MOC_V9_Tab_DLC".Translate(),
                "MOC_V9_Tab_System".Translate()
            };

            const int cols = 6;
            float tabW = (inRect.width - 8f) / cols;
            for (int i = 0; i < tabLabels.Length; i++)
            {
                int row = i / cols;
                int col = i % cols;
                Rect r = new Rect(inRect.x + col * tabW, inRect.y + 38f + row * 32f, tabW - 4f, 28f);
                GUI.color = activeTab == i ? new Color(0.95f, 0.85f, 0.45f) : Color.white;
                if (Widgets.ButtonText(r, tabLabels[i]))
                {
                    activeTab = i;
                    rightScroll = Vector2.zero;
                }
                GUI.color = Color.white;
            }

            Rect body = new Rect(inRect.x, inRect.y + 108f, inRect.width, inRect.height - 112f);
            Widgets.DrawLineHorizontal(body.x, body.y - 4f, body.width);

            if (activeTab <= 2 || activeTab == 4 || activeTab == 5 || activeTab == 6 || activeTab == 7 || activeTab == 8 || activeTab == 9)
            {
                DrawPawnSplitLayout(body, gc, cfg, false);
            }
            else if (activeTab == 3)
            {
                DrawPawnSplitLayout(body, gc, cfg, true);
            }
            else if (activeTab == 10)
            {
                DrawDlcTab(body);
            }
            else
            {
                DrawSystemTab(body, gc, cfg);
            }
        }

        private void DrawPawnSplitLayout(Rect body, GameComponent_ConcordanceV9 gc, ConcordanceV9Settings cfg, bool includeNonMages)
        {
            float leftW = Mathf.Clamp(body.width * 0.25f, 210f, 280f);
            Rect leftRect = new Rect(body.x, body.y, leftW, body.height);
            Rect rightRect = new Rect(leftRect.xMax + 12f, body.y, body.width - leftW - 12f, body.height);

            searchFilter = Widgets.TextField(new Rect(leftRect.x, leftRect.y, leftRect.width, 26f), searchFilter);
            Rect listOuter = new Rect(leftRect.x, leftRect.y + 32f, leftRect.width, leftRect.height - 32f);

            var allMages = includeNonMages ? PawnsFinder.AllMaps_FreeColonistsSpawned : gc.GetColonyMagesCached();
            var filtered = new List<Pawn>();
            for (int i = 0; i < allMages.Count; i++)
            {
                Pawn mp = allMages[i];
                if (mp == null || mp.Dead || mp.Destroyed) continue;
                if (string.IsNullOrEmpty(searchFilter) || mp.LabelShortCap.IndexOf(searchFilter, StringComparison.OrdinalIgnoreCase) >= 0)
                    filtered.Add(mp);
            }

            if (filtered.Count == 0)
            {
                Widgets.Label(listOuter, "MOC_V9_UI_NoMages".Translate());
                return;
            }

            Pawn selected = null;
            for (int i = 0; i < filtered.Count; i++)
            {
                if (filtered[i].thingIDNumber == selectedPawnId) { selected = filtered[i]; break; }
            }
            if (selected == null)
            {
                selected = filtered[0];
                selectedPawnId = selected.thingIDNumber;
            }

            Rect view = new Rect(0f, 0f, listOuter.width - 18f, Mathf.Max(listOuter.height, filtered.Count * 38f));
            Widgets.BeginScrollView(listOuter, ref leftScroll, view);
            float y = 2f;
            for (int i = 0; i < filtered.Count; i++)
            {
                Pawn mp = filtered[i];
                Rect row = new Rect(0f, y, view.width, 34f);
                if (mp.thingIDNumber == selectedPawnId) Widgets.DrawHighlightSelected(row);
                else if (Mouse.IsOver(row)) Widgets.DrawHighlight(row);

                var c = mp.TryGetComp<CompManaCore>();
                bool isMage = c != null && c.IsMage;
                string line;
                if (includeNonMages)
                    line = isMage ? $"{mp.LabelShortCap}  [S{c.Stage}]" : $"{mp.LabelShortCap}  [-]";
                else
                    line = $"{mp.LabelShortCap}  [S{c?.Stage ?? 0} | {gc.GetOrCreateAnatomy(mp).AverageIntegrity():0}%]";
                Widgets.Label(new Rect(6f, y + 6f, row.width - 10f, 24f), line);
                if (Widgets.ButtonInvisible(row)) selectedPawnId = mp.thingIDNumber;
                y += 38f;
            }
            Widgets.EndScrollView();

            if (activeTab == 0) DrawAnatomyPanel(rightRect, selected, gc, cfg);
            else if (activeTab == 1) DrawEvolutionPanel(rightRect, selected, gc, cfg);
            else if (activeTab == 2) DrawChannelsRecoveryAgingPanel(rightRect, selected, filtered, gc, cfg);
            else if (activeTab == 3) DrawEduHeredityPanel(rightRect, selected, filtered, gc, cfg);
            else if (activeTab == 4) DrawMagicCraftPanel(rightRect, selected, gc, cfg);
            else if (activeTab == 5) DrawCombatPanel(rightRect, selected, filtered, gc, cfg);
            else if (activeTab == 6) DrawIndustryPanel(rightRect, selected, gc);
            else if (activeTab == 7) DrawWorldPoliticsPanel(rightRect, selected, gc);
            else if (activeTab == 8) DrawLifeSpacesPanel(rightRect, selected, gc);
            else DrawEndgameSocietyPanel(rightRect, selected, gc);
        }

        private void DrawAnatomyPanel(Rect rect, Pawn pawn, GameComponent_ConcordanceV9 gc, ConcordanceV9Settings cfg)
        {
            if (!cfg.IsModuleActive(ConcordanceV9Module.CoreAnatomy))
            {
                Widgets.Label(rect, "MOC_V9_UI_ModuleDisabled".Translate("MOC_V9_Mod_CoreAnatomy".Translate()));
                return;
            }

            var anat = gc.GetOrCreateAnatomy(pawn);
            Rect view = new Rect(0f, 0f, rect.width - 20f, 520f);
            Widgets.BeginScrollView(rect, ref rightScroll, view);

            float y = 4f;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 28f), "MOC_V9_Anatomy_Header".Translate(pawn.LabelShortCap));
            Text.Font = GameFont.Small;
            y += 32f;

            Widgets.Label(new Rect(0f, y, view.width, 24f),
                "MOC_V9_Anatomy_Summary".Translate(
                    anat.AverageIntegrity().ToString("0.0"),
                    anat.CastEfficiencyMultiplier().ToString("P0"),
                    anat.RuptureResistance().ToString("P0")));
            y += 32f;

            for (int i = 0; i < 5; i++)
            {
                CorePartKind part = (CorePartKind)i;
                float val = anat.GetIntegrity(part);
                int tier = anat.GetTier(part);

                Rect card = new Rect(0f, y, view.width, 76f);
                Widgets.DrawMenuSection(card);

                Widgets.Label(new Rect(10f, y + 6f, card.width - 240f, 24f),
                    "MOC_V9_Part_Line".Translate(("MOC_V9_Part_" + part).Translate(), tier, val.ToString("0")));

                Rect bar = new Rect(10f, y + 32f, card.width - 250f, 20f);
                Widgets.FillableBar(bar, val / 100f);

                Widgets.Label(new Rect(10f, y + 54f, card.width - 250f, 20f),
                    ("MOC_V9_PartDesc_" + part).Translate());

                if (Widgets.ButtonText(new Rect(card.xMax - 224f, y + 12f, 104f, 48f), "MOC_V9_Btn_Repair".Translate()))
                {
                    ConcordanceV9CoreMechanics.TryRepairPart(pawn, part);
                }
                if (Widgets.ButtonText(new Rect(card.xMax - 112f, y + 12f, 104f, 48f),
                        tier >= 5 ? "MOC_V9_Btn_MaxTier".Translate() : "MOC_V9_Btn_Upgrade".Translate()))
                {
                    ConcordanceV9CoreMechanics.TryUpgradePart(pawn, part);
                }
                y += 84f;
            }

            Widgets.EndScrollView();
        }

        private void DrawEvolutionPanel(Rect rect, Pawn pawn, GameComponent_ConcordanceV9 gc, ConcordanceV9Settings cfg)
        {
            if (!cfg.IsModuleActive(ConcordanceV9Module.CoreEvolution))
            {
                Widgets.Label(rect, "MOC_V9_UI_ModuleDisabled".Translate("MOC_V9_Mod_CoreEvolution".Translate()));
                return;
            }

            var evo = gc.GetOrCreateEvolution(pawn);
            Rect view = new Rect(0f, 0f, rect.width - 20f, 820f);
            Widgets.BeginScrollView(rect, ref rightScroll, view);

            float y = 4f;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 28f),
                "MOC_V9_Evo_Header".Translate(pawn.LabelShortCap, ("MOC_V9_Evo_" + evo.path).Translate()));
            Text.Font = GameFont.Small;
            y += 32f;

            Widgets.Label(new Rect(0f, y, view.width, 24f),
                "MOC_V9_Evo_Metrics".Translate(
                    evo.secondaryReserve.ToString("0.0"),
                    evo.surgeCharge.ToString("0"),
                    gc.collectiveManaPool.ToString("0.0"),
                    gc.collectiveManaMax.ToString("0.0")));
            y += 30f;

            if (evo.path == CoreEvolutionPath.Artificial)
            {
                if (Widgets.ButtonText(new Rect(0f, y, 260f, 28f),
                        "MOC_V9_Btn_InstallArtModule".Translate(evo.artificialModules)))
                {
                    ConcordanceV9CoreMechanics.TryInstallArtificialModule(pawn);
                }
                y += 36f;
            }

            for (int i = 0; i <= 8; i++)
            {
                CoreEvolutionPath ep = (CoreEvolutionPath)i;
                bool active = evo.path == ep;
                Rect card = new Rect(0f, y, view.width, 68f);
                Widgets.DrawMenuSection(card);
                if (active) Widgets.DrawHighlightSelected(card);

                Widgets.Label(new Rect(10f, y + 6f, card.width - 170f, 22f),
                    ("MOC_V9_Evo_" + ep).Translate());
                Widgets.Label(new Rect(10f, y + 28f, card.width - 170f, 36f),
                    ("MOC_V9_EvoDesc_" + ep).Translate());

                if (!active)
                {
                    if (Widgets.ButtonText(new Rect(card.xMax - 154f, y + 16f, 144f, 36f), "MOC_V9_Btn_SelectEvo".Translate()))
                    {
                        ConcordanceV9CoreMechanics.TrySetEvolutionPath(pawn, ep);
                    }
                }
                else
                {
                    Widgets.Label(new Rect(card.xMax - 144f, y + 22f, 134f, 24f), "MOC_V9_Evo_Current".Translate());
                }
                y += 74f;
            }

            Widgets.EndScrollView();
        }

        private void DrawChannelsRecoveryAgingPanel(
            Rect rect,
            Pawn pawn,
            List<Pawn> allMages,
            GameComponent_ConcordanceV9 gc,
            ConcordanceV9Settings cfg)
        {
            var prefs = gc.GetOrCreateRecovery(pawn);
            var aging = gc.GetOrCreateAging(pawn);

            Rect view = new Rect(0f, 0f, rect.width - 20f, 700f);
            Widgets.BeginScrollView(rect, ref rightScroll, view);

            float y = 4f;
            // Mechanic 03: Body channels snapshot
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Channels_Header".Translate());
            Text.Font = GameFont.Small;
            y += 28f;

            bool hasBlock = pawn.health?.hediffSet?.HasHediff(DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ChannelBlockage")) == true;
            bool hasBurn = pawn.health?.hediffSet?.HasHediff(DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ChannelBurn")) == true;
            bool hasConduit = pawn.health?.hediffSet?.HasHediff(DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ArtificialChannel")) == true;
            Widgets.Label(new Rect(0f, y, view.width, 24f),
                "MOC_V9_Channels_Status".Translate(
                    hasConduit ? "MOC_V9_Yes".Translate() : "MOC_V9_No".Translate(),
                    hasBlock ? "MOC_V9_Yes".Translate() : "MOC_V9_No".Translate(),
                    hasBurn ? "MOC_V9_Yes".Translate() : "MOC_V9_No".Translate()));
            y += 28f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // Mechanic 04: 8 Mana Recovery methods
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_Recovery_Header".Translate(prefs.lastBonusPerRareTick.ToString("0.00"), prefs.lastDominantMethodKey.Translate()));
            Text.Font = GameFont.Small;
            y += 30f;

            float colW = (view.width - 12f) * 0.5f;
            for (int i = 0; i < 8; i++)
            {
                ManaRecoveryMethod m = (ManaRecoveryMethod)i;
                int col = i % 2;
                int row = i / 2;
                Rect r = new Rect(col * (colW + 12f), y + row * 38f, colW, 32f);
                int pr = prefs.GetPriority(m);
                string prText = ("MOC_V9_Prio_" + pr).Translate();
                if (Widgets.ButtonText(r, $"{("MOC_V9_Rec_" + m).Translate()}: {prText}"))
                {
                    prefs.CyclePriority(m);
                }
            }
            y += 4 * 38f + 12f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // Mechanic 05: Magical aging
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Aging_Header".Translate());
            Text.Font = GameFont.Small;
            y += 28f;

            float bioYears = pawn.ageTracker?.AgeBiologicalYearsFloat ?? 0f;
            Widgets.Label(new Rect(0f, y, view.width, 24f),
                "MOC_V9_Aging_Summary".Translate(bioYears.ToString("0.0"), aging.ageDebtYears.ToString("0.0"), aging.agingMultiplier.ToString("0.00")));
            y += 28f;

            aging.agingMultiplier = Mathf.Clamp(
                Widgets.HorizontalSlider(new Rect(0f, y, view.width - 10f, 22f), aging.agingMultiplier, 0.1f, 2.5f, false,
                    "MOC_V9_Aging_Slider".Translate(aging.agingMultiplier.ToString("0.00"))),
                0.1f, 2.5f);
            y += 32f;

            if (Widgets.ButtonText(new Rect(0f, y, 220f, 30f),
                    aging.youthLocked ? "MOC_V9_Btn_UnlockYouth".Translate() : "MOC_V9_Btn_LockYouth".Translate()))
            {
                aging.youthLocked = !aging.youthLocked;
                if (aging.youthLocked && pawn.ageTracker != null)
                    aging.lockedBioTicks = pawn.ageTracker.AgeBiologicalTicks;
            }
            if (Widgets.ButtonText(new Rect(232f, y, 220f, 30f), "MOC_V9_Btn_Rejuvenate".Translate()))
            {
                ConcordanceV9CoreMechanics.TryRejuvenate(pawn, 3f);
            }
            if (Widgets.ButtonText(new Rect(464f, y, 220f, 30f), "MOC_V9_Btn_TransferDebt".Translate()))
            {
                var opts = new List<FloatMenuOption>();
                for (int i = 0; i < allMages.Count; i++)
                {
                    Pawn target = allMages[i];
                    if (target == pawn) continue;
                    opts.Add(new FloatMenuOption(target.LabelShortCap,
                        () => ConcordanceV9CoreMechanics.TryTransferAgeDebt(pawn, target, 1f)));
                }
                if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
            }
            y += 40f;
            Widgets.Label(new Rect(0f, y, view.width, 44f), "MOC_V9_Aging_Note".Translate());

            Widgets.EndScrollView();
        }

        private void DrawEduHeredityPanel(
            Rect rect,
            Pawn pawn,
            List<Pawn> colonists,
            GameComponent_ConcordanceV9 gc,
            ConcordanceV9Settings cfg)
        {
            Rect view = new Rect(0f, 0f, rect.width - 20f, 820f);
            Widgets.BeginScrollView(rect, ref rightScroll, view);
            float y = 4f;
            bool isMage = AwakeningAndControlUtil.IsAlreadyMage(pawn);

            // 16. Academy
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Edu_AcademyHeader".Translate(pawn.LabelShortCap));
            Text.Font = GameFont.Small;
            y += 28f;

            var acad = gc.GetOrCreateAcademy(pawn);
            int rooms = ConcordanceV9EducationAndHeredity.CountAcademyBuildings(pawn.Map);
            string acadState = acad.graduated
                ? "MOC_V9_Edu_Graduated".Translate(acad.termsCompleted)
                : (acad.enrolled ? "MOC_V9_Edu_Enrolled".Translate(("MOC_V9_Track_" + acad.track).Translate(), acad.semesterProgress.ToString("0")) : "MOC_V9_Edu_NotEnrolled".Translate());
            Widgets.Label(new Rect(0f, y, view.width, 22f), "MOC_V9_Edu_AcademyStatus".Translate(acadState, rooms));
            y += 26f;

            Widgets.FillableBar(new Rect(0f, y, view.width - 10f, 16f), acad.semesterProgress / 100f);
            y += 24f;

            if (Widgets.ButtonText(new Rect(0f, y, 220f, 28f), "MOC_V9_Btn_EnrollTrack".Translate()))
            {
                var opts = new List<FloatMenuOption>();
                foreach (AcademyTrack tr in Enum.GetValues(typeof(AcademyTrack)))
                {
                    AcademyTrack cap = tr;
                    opts.Add(new FloatMenuOption(("MOC_V9_Track_" + cap).Translate(),
                        () => ConcordanceV9EducationAndHeredity.TryEnrollAcademy(pawn, cap)));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
            if (Widgets.ButtonText(new Rect(230f, y, 220f, 28f), "MOC_V9_Btn_TakeExam".Translate()))
            {
                ConcordanceV9EducationAndHeredity.TryTakeAcademyExam(pawn);
            }
            y += 38f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 17. Mentoring
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Edu_MentorHeader".Translate());
            Text.Font = GameFont.Small;
            y += 28f;

            var activePair = ConcordanceV9EducationAndHeredity.FindActivePairForApprentice(gc, pawn);
            if (activePair != null)
            {
                string mentorName = "?";
                for (int i = 0; i < colonists.Count; i++)
                    if (colonists[i].thingIDNumber == activePair.mentorId) { mentorName = colonists[i].LabelShortCap; break; }
                Widgets.Label(new Rect(0f, y, view.width, 22f), "MOC_V9_Edu_MentorActive".Translate(mentorName, activePair.bondProgress.ToString("0")));
            }
            else
            {
                Widgets.Label(new Rect(0f, y, view.width, 22f), "MOC_V9_Edu_MentorNone".Translate());
            }
            y += 26f;

            if (Widgets.ButtonText(new Rect(0f, y, 260f, 28f), "MOC_V9_Btn_AssignMentor".Translate()))
            {
                var opts = new List<FloatMenuOption>();
                for (int i = 0; i < colonists.Count; i++)
                {
                    Pawn cand = colonists[i];
                    if (cand == pawn) continue;
                    opts.Add(new FloatMenuOption(cand.LabelShortCap,
                        () => ConcordanceV9EducationAndHeredity.TryAssignMentor(cand, pawn)));
                }
                if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
            }
            y += 38f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 19. Magical Literacy
            var lit = gc.GetOrCreateLiteracy(pawn);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Edu_LiteracyHeader".Translate());
            Text.Font = GameFont.Small;
            y += 28f;

            Widgets.Label(new Rect(0f, y, view.width, 22f),
                "MOC_V9_Edu_LiteracyStatus".Translate(
                    ("MOC_V9_LitRank_" + lit.Rank).Translate(),
                    lit.score.ToString("0"),
                    lit.TranslationErrorChance().ToString("P0"),
                    lit.studySessions));
            y += 26f;
            if (Widgets.ButtonText(new Rect(0f, y, 260f, 28f), "MOC_V9_Btn_StudySession".Translate()))
            {
                ConcordanceV9EducationAndHeredity.TryStudySession(pawn);
            }
            y += 38f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 20. Heredity & Biotech MagicGenes
            var hered = ConcordanceV9EducationAndHeredity.InspectHeredity(pawn);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Edu_HeredityHeader".Translate());
            Text.Font = GameFont.Small;
            y += 28f;

            string geneAffText = string.IsNullOrEmpty(hered.geneAffinity) ? "-" : hered.geneAffinity;
            Widgets.Label(new Rect(0f, y, view.width, 24f),
                "MOC_V9_Edu_HeredityStatus".Translate(
                    ConcordanceV9DLC.HasBiotech ? "MOC_V9_Active".Translate() : "MOC_V9_NotInstalled".Translate(),
                    hered.magicGeneCount,
                    geneAffText,
                    hered.generationHint));
            y += 26f;

            if (Widgets.ButtonText(new Rect(0f, y, 290f, 28f), "MOC_V9_Btn_CheckInheritance".Translate()))
            {
                var opts = new List<FloatMenuOption>();
                for (int i = 0; i < colonists.Count; i++)
                {
                    Pawn partner = colonists[i];
                    if (partner == pawn) continue;
                    float chance = ConcordanceV9EducationAndHeredity.EstimateChildMagicChance(pawn, partner);
                    opts.Add(new FloatMenuOption(
                        "MOC_V9_Edu_InheritOption".Translate(partner.LabelShortCap, chance.ToString("P0")),
                        () => { }));
                }
                if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
            }
            y += 38f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 18. 12 Awakening Paths
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Edu_AwakenHeader".Translate());
            Text.Font = GameFont.Small;
            y += 28f;

            var awkRec = gc.GetOrCreateAwakening(pawn);
            if (isMage)
            {
                string via = awkRec.recorded ? ("MOC_V9_Awk_" + awkRec.path).Translate() : "MOC_V9_Edu_AlreadyMageUnknown".Translate();
                Widgets.Label(new Rect(0f, y, view.width, 24f), "MOC_V9_Edu_AwakenedVia".Translate(via));
                y += 28f;
            }
            else
            {
                float colW = (view.width - 12f) * 0.5f;
                for (int i = 0; i < 12; i++)
                {
                    AwakeningPathKind ap = (AwakeningPathKind)i;
                    int col = i % 2;
                    int row = i / 2;
                    Rect btn = new Rect(col * (colW + 12f), y + row * 34f, colW, 30f);
                    if (Widgets.ButtonText(btn, ("MOC_V9_Awk_" + ap).Translate()))
                    {
                        ConcordanceV9EducationAndHeredity.TryAwakenViaPath(pawn, ap);
                    }
                }
                y += 6 * 34f + 8f;
            }

            Widgets.EndScrollView();
        }

        private void DrawMagicCraftPanel(Rect rect, Pawn pawn, GameComponent_ConcordanceV9 gc, ConcordanceV9Settings cfg)
        {
            var recipes = ConcordanceV9MagicCraft.GetSpellforgeRecipes(pawn);
            var evos = ConcordanceV9MagicCraft.GetPawnEvolutions(gc, pawn.thingIDNumber);
            int totalHeight = 420 + Mathf.Max(1, recipes.Count) * 44 + Mathf.Max(1, evos.Count) * 34 + Mathf.Max(1, gc.runePrograms.Count) * 42;
            Rect view = new Rect(0f, 0f, rect.width - 20f, Mathf.Max(rect.height, totalHeight));
            Widgets.BeginScrollView(rect, ref rightScroll, view);
            float y = 4f;

            // 06. Spellforge Meta-Builder
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_MC_BuilderHeader".Translate(pawn.LabelShortCap, recipes.Count));
            Text.Font = GameFont.Small;
            y += 28f;
            if (recipes.Count == 0)
            {
                Widgets.Label(new Rect(0f, y, view.width, 24f), "MOC_V9_MC_NoRecipes".Translate());
                y += 28f;
            }
            else
            {
                for (int i = 0; i < recipes.Count; i++)
                {
                    var rec = recipes[i];
                    if (rec == null) continue;
                    var mod = ConcordanceV9MagicCraft.GetOrCreateModifier(gc, rec.DefName);
                    Rect row = new Rect(0f, y, view.width, 36f);
                    Widgets.DrawMenuSection(row);
                    Widgets.Label(new Rect(8f, y + 8f, view.width - 280f, 22f),
                        "MOC_V9_MC_RecipeRow".Translate(rec.DefName, rec.Count, mod.calibrationLevel));
                    if (Widgets.ButtonText(new Rect(row.xMax - 266f, y + 4f, 150f, 28f),
                            ("MOC_V9_ModProf_" + mod.profile).Translate()))
                    {
                        mod.profile = (SpellModifierProfile)(((int)mod.profile + 1) % 5);
                    }
                    if (Widgets.ButtonText(new Rect(row.xMax - 110f, y + 4f, 102f, 28f),
                            mod.calibrationLevel >= 3 ? "MOC_V9_Btn_MaxTier".Translate() : "MOC_V9_Btn_Calibrate".Translate()))
                    {
                        ConcordanceV9MagicCraft.TryCalibrateModifier(pawn, rec.DefName);
                    }
                    y += 42f;
                }
            }
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 07 & 10. Elemental Reactions + Interrupt Counter
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_MC_ReactionsHeader".Translate(gc.discoveredReactions.Count, 13));
            Text.Font = GameFont.Small;
            y += 26f;
            Widgets.Label(new Rect(0f, y, view.width, 24f),
                "MOC_V9_MC_InterruptStatus".Translate(ConcordanceV9MagicCraft.GetInterruptCount(gc, pawn)));
            y += 28f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 08. Spell Evolution
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_MC_EvoHeader".Translate(evos.Count));
            Text.Font = GameFont.Small;
            y += 28f;
            if (evos.Count == 0)
            {
                Widgets.Label(new Rect(0f, y, view.width, 24f), "MOC_V9_MC_NoEvolutions".Translate());
                y += 26f;
            }
            else
            {
                for (int i = 0; i < evos.Count; i++)
                {
                    var ev = evos[i];
                    Widgets.Label(new Rect(4f, y + 4f, view.width - 170f, 22f),
                        "MOC_V9_MC_EvoRow".Translate(ev.spellDefName, ev.casts, ev.Tier));
                    if (Widgets.ButtonText(new Rect(view.width - 160f, y, 152f, 26f),
                            ("MOC_V9_EvoBranch_" + ev.branch).Translate()))
                    {
                        ev.branch = (SpellEvolutionBranch)(((int)ev.branch + 1) % 5);
                    }
                    y += 32f;
                }
            }
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 09. Rune Programming (linked to built MOC_ContourNode)
            ThingDef nodeDef = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ContourNode");
            int nodeCount = (pawn.Map != null && nodeDef != null) ? pawn.Map.listerThings.ThingsOfDef(nodeDef).Count : 0;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width - 210f, 26f), "MOC_V9_MC_RuneHeader".Translate(nodeCount));
            Text.Font = GameFont.Small;
            if (Widgets.ButtonText(new Rect(view.width - 200f, y, 192f, 26f), "MOC_V9_Btn_AddRuneProgram".Translate()))
            {
                ConcordanceV9MagicCraft.AddRuneProgram(gc);
            }
            y += 34f;

            for (int i = gc.runePrograms.Count - 1; i >= 0; i--)
            {
                var rp = gc.runePrograms[i];
                Rect row = new Rect(0f, y, view.width, 34f);
                Widgets.DrawMenuSection(row);
                float x = 6f;
                if (Widgets.ButtonText(new Rect(x, y + 4f, 64f, 26f), rp.enabled ? "MOC_V9_Yes".Translate() : "MOC_V9_No".Translate()))
                    rp.enabled = !rp.enabled;
                x += 70f;
                if (Widgets.ButtonText(new Rect(x, y + 4f, 150f, 26f), ("MOC_V9_RuneTrg_" + rp.trigger).Translate()))
                    rp.trigger = (RuneTriggerKind)(((int)rp.trigger + 1) % 5);
                x += 156f;
                if (Widgets.ButtonText(new Rect(x, y + 4f, 140f, 26f), ("MOC_V9_RuneCond_" + rp.condition).Translate()))
                    rp.condition = (RuneConditionKind)(((int)rp.condition + 1) % 4);
                x += 146f;
                if (Widgets.ButtonText(new Rect(x, y + 4f, 150f, 26f), ("MOC_V9_RuneAct_" + rp.action).Translate()))
                    rp.action = (RuneActionKind)(((int)rp.action + 1) % 4);
                x += 156f;
                Widgets.Label(new Rect(x, y + 7f, 60f, 20f), $"#{rp.fireCount}");
                if (Widgets.ButtonText(new Rect(row.xMax - 40f, y + 4f, 32f, 26f), "X"))
                    gc.runePrograms.RemoveAt(i);
                y += 40f;
            }

            Widgets.EndScrollView();
        }

        private void DrawCombatPanel(Rect rect, Pawn pawn, List<Pawn> mages, GameComponent_ConcordanceV9 gc, ConcordanceV9Settings cfg)
        {
            Rect view = new Rect(0f, 0f, rect.width - 20f, 640f);
            Widgets.BeginScrollView(rect, ref rightScroll, view);
            float y = 4f;

            // 11. Active Mage Duels
            int wins = gc.duelWinsByPawn.TryGetValue(pawn.thingIDNumber, out int wc) ? wc : 0;
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Cmb_DuelHeader".Translate(pawn.LabelShortCap, wins));
            Text.Font = GameFont.Small;
            y += 28f;
            if (gc.activeDuel != null && !gc.activeDuel.finished)
            {
                Widgets.Label(new Rect(0f, y, view.width, 24f),
                    "MOC_V9_Cmb_DuelProgress".Translate(gc.activeDuel.round, gc.activeDuel.scoreA.ToString("0.0"), gc.activeDuel.scoreB.ToString("0.0")));
            }
            else
            {
                Widgets.Label(new Rect(0f, y, view.width, 24f), "MOC_V9_Cmb_DuelIdle".Translate());
            }
            y += 28f;
            if (Widgets.ButtonText(new Rect(0f, y, 240f, 28f), "MOC_V9_Btn_StartDuel".Translate()))
            {
                var opts = new List<FloatMenuOption>();
                for (int i = 0; i < mages.Count; i++)
                {
                    Pawn opp = mages[i];
                    if (opp == pawn) continue;
                    opts.Add(new FloatMenuOption(opp.LabelShortCap,
                        () => ConcordanceV9Combat.TryStartDuel(pawn, opp, DuelRuleKind.NonLethal)));
                    opts.Add(new FloatMenuOption($"{opp.LabelShortCap} ({("MOC_V9_DuelRule_HonorMatch").Translate()})",
                        () => ConcordanceV9Combat.TryStartDuel(pawn, opp, DuelRuleKind.HonorMatch)));
                }
                if (opts.Count > 0) Find.WindowStack.Add(new FloatMenu(opts));
            }
            y += 38f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 12. Domains
            var dom = ConcordanceV9Combat.GetActiveDomain(pawn);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Cmb_DomainHeader".Translate());
            Text.Font = GameFont.Small;
            y += 28f;
            if (dom != null)
            {
                Widgets.Label(new Rect(0f, y, view.width, 24f),
                    "MOC_V9_Cmb_DomainActive".Translate(dom.affinity ?? "-", dom.radius.ToString("0.0"), dom.Strength.ToString("0.0")));
            }
            else
            {
                Widgets.Label(new Rect(0f, y, view.width, 24f), "MOC_V9_Cmb_DomainNone".Translate());
            }
            y += 26f;
            if (Widgets.ButtonText(new Rect(0f, y, 260f, 28f), "MOC_V9_Btn_ReinforceDomain".Translate()))
            {
                ConcordanceV9Combat.TryReinforceDomain(pawn);
            }
            y += 38f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 13. Combat Formations
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_Cmb_FormHeader".Translate(("MOC_V9_Form_" + gc.activeFormation).Translate()));
            Text.Font = GameFont.Small;
            y += 28f;
            float fw = (view.width - 16f) / 5f;
            for (int i = 0; i < 5; i++)
            {
                CombatFormationKind fk = (CombatFormationKind)i;
                Rect br = new Rect(i * (fw + 4f), y, fw, 30f);
                GUI.color = gc.activeFormation == fk ? new Color(0.95f, 0.85f, 0.45f) : Color.white;
                if (Widgets.ButtonText(br, ("MOC_V9_Form_" + fk).Translate()))
                    gc.activeFormation = fk;
                GUI.color = Color.white;
            }
            y += 42f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 14. Spell Interception
            bool intOn = ConcordanceV9Combat.IsInterceptEnabled(gc, pawn);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Cmb_InterceptHeader".Translate(gc.interceptionsTotal));
            Text.Font = GameFont.Small;
            y += 28f;
            if (Widgets.ButtonText(new Rect(0f, y, 280f, 28f),
                    intOn ? "MOC_V9_Btn_InterceptOn".Translate() : "MOC_V9_Btn_InterceptOff".Translate()))
            {
                ConcordanceV9Combat.ToggleIntercept(gc, pawn);
            }
            y += 38f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 15. Deep Non-Lethal Surrender
            int wavering = ConcordanceV9Combat.CountWaveringHostiles(pawn.Map);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_Cmb_SurrenderHeader".Translate(wavering, gc.surrendersAcceptedTotal));
            Text.Font = GameFont.Small;
            y += 28f;
            if (Widgets.ButtonText(new Rect(0f, y, 290f, 30f), "MOC_V9_Btn_DemandSurrender".Translate()))
            {
                ConcordanceV9Combat.TryDemandSurrender(pawn);
            }

            Widgets.EndScrollView();
        }

        private void DrawIndustryPanel(Rect rect, Pawn pawn, GameComponent_ConcordanceV9 gc)
        {
            int storages = GameComponent_ConcordanceStorageNet.Self?.ActiveStorages().Count ?? 0;
            Rect view = new Rect(0f, 0f, rect.width - 20f, 680f + gc.golems.Count * 28f);
            Widgets.BeginScrollView(rect, ref rightScroll, view);
            float y = 4f;

            // 21. Mana Grid
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Ind_GridHeader".Translate(gc.manaGridEnergy.ToString("0"), gc.manaGridCapacity.ToString("0"), storages));
            Text.Font = GameFont.Small;
            y += 28f;
            Widgets.FillableBar(new Rect(0f, y, view.width - 10f, 18f), Mathf.Clamp01(gc.manaGridEnergy / Mathf.Max(1f, gc.manaGridCapacity)));
            y += 28f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 22. Non-Electric Production Chains
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Ind_ChainsHeader".Translate(gc.chainRunsTotal));
            Text.Font = GameFont.Small;
            y += 28f;
            float cw = (view.width - 12f) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                ManaChainKind ck = (ManaChainKind)i;
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 34f, cw, 30f);
                if (Widgets.ButtonText(br, ("MOC_V9_Chain_" + ck).Translate()))
                    ConcordanceV9Industry.TryRunManaChain(pawn, ck);
            }
            y += 80f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 23. Golem Builder
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Ind_GolemHeader".Translate(gc.golems.Count, 12));
            Text.Font = GameFont.Small;
            y += 28f;
            if (Widgets.ButtonText(new Rect(0f, y, 280f, 28f), "MOC_V9_Btn_BuildGolem".Translate()))
            {
                var opts = new List<FloatMenuOption>();
                foreach (GolemRoleKind rk in Enum.GetValues(typeof(GolemRoleKind)))
                {
                    GolemRoleKind capR = rk;
                    opts.Add(new FloatMenuOption(("MOC_V9_GolemRole_" + capR).Translate(),
                        () => ConcordanceV9Industry.TryBuildGolem(pawn, capR, GolemCoreMaterial.Crystal)));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }
            y += 34f;
            for (int i = 0; i < gc.golems.Count; i++)
            {
                var g = gc.golems[i];
                Widgets.Label(new Rect(6f, y, view.width - 10f, 22f),
                    "MOC_V9_Ind_GolemRow".Translate(g.id, ("MOC_V9_GolemRole_" + g.role).Translate(), ("MOC_V9_GolemCore_" + g.coreMaterial).Translate(), g.integrity.ToString("0")));
                y += 24f;
            }
            y += 8f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 24. Evolving Artifacts
            var eqArt = ConcordanceV9Industry.FindEquippedArtifact(gc, pawn);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Ind_ArtHeader".Translate(gc.evolvingArtifacts.Count));
            Text.Font = GameFont.Small;
            y += 26f;
            Widgets.Label(new Rect(0f, y, view.width, 24f),
                eqArt != null
                    ? "MOC_V9_Ind_ArtActive".Translate(eqArt.defName, eqArt.Level, eqArt.xp)
                    : "MOC_V9_Ind_ArtNone".Translate());
            y += 32f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 25. Dynamic Magic Economy
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Ind_EcoHeader".Translate(gc.economyContractsDone));
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < 4; i++)
            {
                MarketCategoryKind mk = (MarketCategoryKind)i;
                float mult = (gc.marketMultipliers != null && gc.marketMultipliers.Length > i) ? gc.marketMultipliers[i] : 1f;
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 34f, cw, 30f);
                if (Widgets.ButtonText(br, $"{("MOC_V9_Mkt_" + mk).Translate()} (x{mult:0.00})"))
                    ConcordanceV9Industry.TrySellMarketContract(pawn, mk);
            }

            Widgets.EndScrollView();
        }

        private void DrawWorldPoliticsPanel(Rect rect, Pawn pawn, GameComponent_ConcordanceV9 gc)
        {
            ConcordanceV9World.EnsureWorldFlows(gc);
            int extraH = gc.worldFactionPowers.Count * 22;
            Rect view = new Rect(0f, 0f, rect.width - 20f, 940f + extraH);
            Widgets.BeginScrollView(rect, ref rightScroll, view);
            float y = 4f;
            float cw = (view.width - 12f) * 0.5f;

            // 26. World Mana Flows
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_WP_FlowsHeader".Translate());
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < gc.worldManaFlows.Count; i++)
            {
                var fl = gc.worldManaFlows[i];
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 32f, cw, 28f);
                GUI.color = fl.attuned ? new Color(0.95f, 0.85f, 0.45f) : Color.white;
                if (Widgets.ButtonText(br, $"{fl.labelKey.Translate()} ({fl.strength:0.00})"))
                    ConcordanceV9World.TryAttuneFlow(fl.id);
                GUI.color = Color.white;
            }
            y += 104f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 28. Magical Animals & 30. Expeditions
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_WP_AnimalsHeader".Translate(gc.animalEvolutions.Count));
            Text.Font = GameFont.Small;
            y += 28f;
            if (Widgets.ButtonText(new Rect(0f, y, 280f, 28f), "MOC_V9_Btn_InfuseAnimal".Translate()))
                ConcordanceV9World.TryInfuseAnimal(pawn);
            y += 38f;

            Text.Font = GameFont.Medium;
            string expStat = (gc.activeExpedition != null && gc.activeExpedition.active)
                ? $"{("MOC_V9_Exp_" + gc.activeExpedition.site).Translate()} {gc.activeExpedition.progress}%"
                : "MOC_V9_WP_ExpIdle".Translate().ToString();
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_WP_ExpHeader".Translate(expStat, gc.expeditionsCompleted));
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < 4; i++)
            {
                ExpeditionSiteKind sk = (ExpeditionSiteKind)i;
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 32f, cw, 28f);
                if (Widgets.ButtonText(br, ("MOC_V9_Exp_" + sk).Translate()))
                    ConcordanceV9World.TryLaunchExpedition(pawn, sk, 1);
            }
            y += 74f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 31. Council 6 Factions
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_WP_CouncilHeader".Translate());
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < 6; i++)
            {
                CouncilFactionKind cf = (CouncilFactionKind)i;
                float rep = ConcordanceV9Politics.GetCouncilRep(gc, cf);
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 32f, cw, 28f);
                if (Widgets.ButtonText(br, $"{("MOC_V9_CFac_" + cf).Translate()}: {rep:0} (+60s)"))
                    ConcordanceV9Politics.TryCouncilGift(pawn, cf);
            }
            y += 104f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 32. Colony Laws
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_WP_LawsHeader".Translate());
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < 6; i++)
            {
                ColonyLawKind lk = (ColonyLawKind)i;
                bool on = ConcordanceV9Politics.HasLaw(gc, lk);
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 32f, cw, 28f);
                GUI.color = on ? new Color(0.55f, 0.95f, 0.65f) : Color.white;
                if (Widgets.ButtonText(br, $"{("MOC_V9_Law_" + lk).Translate()}: {(on ? "MOC_V9_Yes".Translate() : "MOC_V9_No".Translate())}"))
                    ConcordanceV9Politics.ToggleLaw(gc, lk);
                GUI.color = Color.white;
            }
            y += 104f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 33. Investigations & 34. Secret Societies
            Text.Font = GameFont.Medium;
            string caseInfo = (gc.activeInvestigation != null && gc.activeInvestigation.active)
                ? $"{gc.activeInvestigation.caseKey.Translate()} ({gc.activeInvestigation.cluesFound}/4)"
                : "MOC_V9_WP_NoCase".Translate().ToString();
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_WP_CaseHeader".Translate(caseInfo, gc.casesClosedTotal));
            Text.Font = GameFont.Small;
            y += 28f;
            float b3 = (view.width - 12f) / 3f;
            if (Widgets.ButtonText(new Rect(0f, y, b3, 28f), "MOC_V9_Btn_OpenCase".Translate()))
                ConcordanceV9Politics.TryOpenInvestigation(pawn);
            if (Widgets.ButtonText(new Rect(b3 + 6f, y, b3, 28f), "MOC_V9_Btn_GatherClue".Translate()))
                ConcordanceV9Politics.TryGatherClue(pawn);
            if (Widgets.ButtonText(new Rect((b3 + 6f) * 2f, y, b3, 28f), "MOC_V9_Btn_CloseCase".Translate()))
                ConcordanceV9Politics.TryResolveInvestigation(pawn, true);
            y += 38f;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_WP_SocHeader".Translate(("MOC_V9_Soc_" + gc.joinedSociety).Translate(), gc.societyReputation));
            Text.Font = GameFont.Small;
            y += 28f;
            if (Widgets.ButtonText(new Rect(0f, y, cw, 28f), "MOC_V9_Btn_JoinSociety".Translate()))
                gc.joinedSociety = (SecretSocietyKind)(((int)gc.joinedSociety + 1) % 4);
            if (Widgets.ButtonText(new Rect(cw + 12f, y, cw, 28f), "MOC_V9_Btn_SocietyOp".Translate()))
                ConcordanceV9Politics.TrySocietyOperation(pawn);
            y += 38f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 35. World Factions Power
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_WP_FactionsHeader".Translate(gc.worldFactionPowers.Count));
            Text.Font = GameFont.Small;
            y += 26f;
            for (int i = 0; i < gc.worldFactionPowers.Count; i++)
            {
                var wf = gc.worldFactionPowers[i];
                Widgets.Label(new Rect(6f, y, view.width - 12f, 20f), $"{wf.name} — {wf.arcanePower:0.00}");
                y += 22f;
            }

            Widgets.EndScrollView();
        }

        private void DrawLifeSpacesPanel(Rect rect, Pawn pawn, GameComponent_ConcordanceV9 gc)
        {
            ConcordanceV9Spaces.EnsurePockets(gc);
            Rect view = new Rect(0f, 0f, rect.width - 20f, 1020f);
            Widgets.BeginScrollView(rect, ref rightScroll, view);
            float y = 4f;
            float cw = (view.width - 12f) * 0.5f;
            float b3 = (view.width - 12f) / 3f;

            // 36. Magical Personality
            var pers = ConcordanceV9Life.GetOrCreatePersonality(gc, pawn);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_LS_PersHeader".Translate(pawn.LabelShortCap, ("MOC_V9_Pers_" + (pers?.archetype ?? MagicPersonalityKind.Contemplator)).Translate(), pers?.Level ?? 1));
            Text.Font = GameFont.Small;
            y += 28f;
            if (Widgets.ButtonText(new Rect(0f, y, 260f, 28f), "MOC_V9_Btn_CyclePers".Translate()))
                ConcordanceV9Life.CyclePersonality(gc, pawn);
            y += 38f;

            // 38. Shared Dreams
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_LS_DreamHeader".Translate(gc.sharedDreamsTotal, ("MOC_V9_Dream_" + gc.lastSharedDream).Translate()));
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < 6; i++)
            {
                SharedDreamKind dk = (SharedDreamKind)i;
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 32f, cw, 28f);
                if (Widgets.ButtonText(br, ("MOC_V9_Dream_" + dk).Translate()))
                    ConcordanceV9Life.TryWeaveSharedDream(pawn, dk);
            }
            y += 104f;

            // 39. Persistent Familiars
            var fam = ConcordanceV9Life.GetFamiliar(gc, pawn);
            Text.Font = GameFont.Medium;
            string famInfo = fam != null
                ? $"{fam.nickKey.Translate()} R{fam.Rank} ({fam.bondXp})"
                : "MOC_V9_LS_NoFam".Translate().ToString();
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_LS_FamHeader".Translate(famInfo));
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < 6; i++)
            {
                FamiliarFormKind fk = (FamiliarFormKind)i;
                Rect br = new Rect((i % 3) * (b3 + 6f), y + (i / 3) * 32f, b3, 28f);
                if (Widgets.ButtonText(br, ("MOC_V9_Fam_" + fk).Translate()))
                    ConcordanceV9Life.TryBindFamiliar(pawn, fk);
            }
            y += 66f;
            if (fam != null && Widgets.ButtonText(new Rect(0f, y, 240f, 28f), "MOC_V9_Btn_FeedFam".Translate()))
                ConcordanceV9Life.TryFeedFamiliar(pawn);
            y += 38f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 41. Pocket Dimensions
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_LS_PocketHeader".Translate());
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < gc.pocketDimensions.Count; i++)
            {
                var pd = gc.pocketDimensions[i];
                Rect row = new Rect(0f, y, view.width, 32f);
                Widgets.Label(new Rect(4f, y + 6f, view.width - 330f, 22f),
                    "MOC_V9_LS_PocketRow".Translate(("MOC_V9_Pkt_" + pd.kind).Translate(), pd.tier, pd.stability.ToString("0"), pd.storedSilver));
                if (Widgets.ButtonText(new Rect(row.xMax - 320f, y + 2f, 102f, 26f), "MOC_V9_Btn_Stab".Translate()))
                    ConcordanceV9Spaces.TryStabilizePocket(i);
                if (Widgets.ButtonText(new Rect(row.xMax - 212f, y + 2f, 102f, 26f), "MOC_V9_Btn_Dep50".Translate()))
                    ConcordanceV9Spaces.TryDepositSilverToPocket(pawn, i, 50);
                if (Widgets.ButtonText(new Rect(row.xMax - 104f, y + 2f, 102f, 26f), "MOC_V9_Btn_Wit50".Translate()))
                    ConcordanceV9Spaces.TryWithdrawSilverFromPocket(pawn, i, 50);
                y += 36f;
            }
            y += 8f;

            // 42. Living Buildings
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_LS_LivingHeader".Translate(gc.livingBuildingLevel, gc.livingBuildingResonance.ToString("0")));
            Text.Font = GameFont.Small;
            y += 28f;
            if (Widgets.ButtonText(new Rect(0f, y, 280f, 28f), "MOC_V9_Btn_AwakenLiving".Translate()))
                ConcordanceV9Spaces.TryAwakenLivingBuilding(pawn);
            y += 38f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 43. 10 Specialized Rooms
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_LS_RoomsHeader".Translate(ConcordanceV9Spaces.CountConsecratedRooms(gc), ConcordanceV9Spaces.RoomCount));
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < ConcordanceV9Spaces.RoomCount; i++)
            {
                SpecializedRoomKind rk = (SpecializedRoomKind)i;
                bool on = ConcordanceV9Spaces.IsRoomConsecrated(gc, rk);
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 30f, cw, 26f);
                GUI.color = on ? new Color(0.55f, 0.95f, 0.65f) : Color.white;
                if (Widgets.ButtonText(br, $"{("MOC_V9_Room_" + rk).Translate()}: {(on ? "MOC_V9_Yes".Translate() : "MOC_V9_No".Translate())}"))
                    ConcordanceV9Spaces.TryConsecrateRoom(pawn, rk);
                GUI.color = Color.white;
            }
            y += 160f;

            // 44. Arcane Transport & 45. Mobile Colony
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_LS_TransHeader".Translate(gc.arcaneTransitsTotal));
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < 4; i++)
            {
                ArcaneTransportKind tk = (ArcaneTransportKind)i;
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 30f, cw, 26f);
                if (Widgets.ButtonText(br, ("MOC_V9_Trans_" + tk).Translate()))
                    ConcordanceV9Spaces.TryArcaneTransport(pawn, tk);
            }
            y += 68f;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_LS_MobHeader".Translate(
                    gc.mobileCitadelActive ? "MOC_V9_Active".Translate() : "MOC_V9_No".Translate(),
                    gc.mobileCitadelTier,
                    gc.mobileCitadelCharge.ToString("0")));
            Text.Font = GameFont.Small;
            y += 28f;
            if (Widgets.ButtonText(new Rect(0f, y, 280f, 28f), "MOC_V9_Btn_ToggleMobile".Translate()))
                ConcordanceV9Spaces.TryToggleMobileCitadel(pawn);

            Widgets.EndScrollView();
        }

        private void DrawEndgameSocietyPanel(Rect rect, Pawn pawn, GameComponent_ConcordanceV9 gc)
        {
            ConcordanceV9Endgame.EnsureArrays(gc);
            Rect view = new Rect(0f, 0f, rect.width - 20f, 1280f);
            Widgets.BeginScrollView(rect, ref rightScroll, view);
            float y = 4f;
            float cw = (view.width - 12f) * 0.5f;
            float b3 = (view.width - 12f) / 3f;

            // 46. Experimental Science & 47. Unknown Relics
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_ES_SciHeader".Translate(gc.experimentsSucceeded, gc.decodedRelicsTotal));
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < 4; i++)
            {
                ScienceTrackKind sk = (ScienceTrackKind)i;
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 30f, cw, 26f);
                if (Widgets.ButtonText(br, ("MOC_V9_Sci_" + sk).Translate()))
                    ConcordanceV9Endgame.TryRunExperiment(pawn, sk);
            }
            y += 68f;
            if (Widgets.ButtonText(new Rect(0f, y, cw, 28f), "MOC_V9_Btn_FindRelic".Translate()))
                ConcordanceV9Endgame.TryRecoverUnknownRelic(pawn);
            if (Widgets.ButtonText(new Rect(cw + 12f, y, cw, 28f), "MOC_V9_Btn_DecodeRelic".Translate()))
                ConcordanceV9Endgame.TryDecodeRelic(pawn);
            y += 38f;

            // 48. Custom Magic School
            Text.Font = GameFont.Medium;
            string schInfo = gc.customSchoolFounded
                ? $"{("MOC_V9_SchFoc_" + gc.customSchoolFocus).Translate()} R{gc.customSchoolRank}"
                : "MOC_V9_ES_NoSchool".Translate().ToString();
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_ES_SchoolHeader".Translate(schInfo));
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < 4; i++)
            {
                CustomSchoolFocus cf = (CustomSchoolFocus)i;
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 30f, cw, 26f);
                if (Widgets.ButtonText(br, ("MOC_V9_SchFoc_" + cf).Translate()))
                    ConcordanceV9Endgame.TryFoundOrUpgradeSchool(pawn, cf);
            }
            y += 68f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // 49. 10 Megaprojects
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_ES_MegaHeader".Translate(ConcordanceV9Endgame.CountCompletedMegaprojects(gc), ConcordanceV9Endgame.MegaprojectCount));
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < ConcordanceV9Endgame.MegaprojectCount; i++)
            {
                MegaprojectKind mk = (MegaprojectKind)i;
                int pct = gc.megaprojectProgress[i];
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 30f, cw, 26f);
                GUI.color = pct >= 100 ? new Color(0.55f, 0.95f, 0.65f) : Color.white;
                if (Widgets.ButtonText(br, $"{("MOC_V9_Mega_" + mk).Translate()} ({pct}%)"))
                    ConcordanceV9Endgame.TryAdvanceMegaproject(pawn, mk);
                GUI.color = Color.white;
            }
            y += 160f;

            // 50. 10 Campaign Endings
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_ES_EndHeader".Translate());
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 0; i < ConcordanceV9Endgame.EndingCount; i++)
            {
                CampaignEndingKind ek = (CampaignEndingKind)i;
                bool open = ConcordanceV9Endgame.IsEndingUnlocked(gc, ek);
                Rect br = new Rect((i % 2) * (cw + 12f), y + (i / 2) * 30f, cw, 26f);
                GUI.color = open ? new Color(0.95f, 0.85f, 0.45f) : new Color(0.65f, 0.65f, 0.65f);
                if (Widgets.ButtonText(br, $"{(open ? "★ " : "")}{("MOC_V9_End_" + ek).Translate()}"))
                    ConcordanceV9Endgame.TryProclaimEnding(ek);
                GUI.color = Color.white;
            }
            y += 160f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            // Stage 12: 10 Colony Doctrines & 6 Hybrids
            DoctrineHybridKind hyb = ConcordanceV9Society.ComputeHybrid(gc.primaryDoctrine, gc.secondaryDoctrine);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_ES_DocHeader".Translate(
                    ("MOC_V9_Doc_" + gc.primaryDoctrine).Translate(),
                    ("MOC_V9_Doc_" + gc.secondaryDoctrine).Translate(),
                    ("MOC_V9_Hyb_" + hyb).Translate()));
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 1; i <= 10; i++)
            {
                ColonyDoctrineKind dk = (ColonyDoctrineKind)i;
                Rect br = new Rect(((i - 1) % 2) * (cw + 12f), y + ((i - 1) / 2) * 30f, cw, 26f);
                bool active = gc.primaryDoctrine == dk || gc.secondaryDoctrine == dk;
                GUI.color = active ? new Color(0.95f, 0.85f, 0.45f) : Color.white;
                if (Widgets.ButtonText(br, ("MOC_V9_Doc_" + dk).Translate()))
                {
                    if (gc.primaryDoctrine == ColonyDoctrineKind.None || gc.primaryDoctrine == dk)
                        ConcordanceV9Society.SetDoctrine(gc, dk, gc.secondaryDoctrine);
                    else
                        ConcordanceV9Society.SetDoctrine(gc, gc.primaryDoctrine, dk);
                }
                GUI.color = Color.white;
            }
            y += 160f;

            // Stage 12: 20 Active Mage Professions
            var curProf = ConcordanceV9Society.GetProfession(gc, pawn);
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f),
                "MOC_V9_ES_ProfHeader".Translate(
                    pawn.LabelShortCap,
                    ("MOC_V9_Prof_" + (curProf?.profession ?? MageProfessionKind.None)).Translate(),
                    curProf?.Rank ?? 0));
            Text.Font = GameFont.Small;
            y += 28f;
            for (int i = 1; i <= 20; i++)
            {
                MageProfessionKind pk = (MageProfessionKind)i;
                Rect br = new Rect(((i - 1) % 3) * (b3 + 6f), y + ((i - 1) / 3) * 28f, b3, 24f);
                bool isCur = curProf != null && curProf.profession == pk;
                GUI.color = isCur ? new Color(0.50f, 0.90f, 0.98f) : Color.white;
                if (Widgets.ButtonText(br, ("MOC_V9_Prof_" + pk).Translate()))
                    ConcordanceV9Society.AssignProfession(gc, pawn, pk);
                GUI.color = Color.white;
            }

            Widgets.EndScrollView();
        }

        private void DrawDlcTab(Rect rect)
        {
            Rect view = new Rect(0f, 0f, rect.width - 20f, 600f);
            Widgets.BeginScrollView(rect, ref rightScroll, view);
            float y = 4f;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 28f),
                "MOC_V9_DLC_Header".Translate(ConcordanceV9DLC.ActiveDlcCount(), ConcordanceV9DLC.ActiveSynergyCount()));
            Text.Font = GameFont.Small;
            y += 34f;

            string[] dlcKeys = { "Royalty", "Ideology", "Biotech", "Anomaly", "Odyssey" };
            for (int i = 0; i < ConcordanceV9DLC.AllDlcIds.Length; i++)
            {
                bool on = ConcordanceV9DLC.IsActive(ConcordanceV9DLC.AllDlcIds[i]);
                GUI.color = on ? new Color(0.55f, 0.95f, 0.65f) : new Color(0.75f, 0.75f, 0.75f);
                Widgets.Label(new Rect(0f, y, view.width, 24f),
                    "MOC_V9_DLC_Row".Translate(dlcKeys[i], on ? "MOC_V9_Active".Translate() : "MOC_V9_NotInstalled".Translate()));
                GUI.color = Color.white;
                y += 24f;
            }

            y += 14f;
            Widgets.DrawLineHorizontal(0f, y, view.width);
            y += 10f;

            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, y, view.width, 26f), "MOC_V9_Syn_Header".Translate());
            Text.Font = GameFont.Small;
            y += 30f;

            for (int i = 0; i < ConcordanceV9DLC.Synergies.Length; i++)
            {
                var syn = ConcordanceV9DLC.Synergies[i];
                bool on = syn.Active;
                GUI.color = on ? new Color(0.95f, 0.85f, 0.45f) : new Color(0.68f, 0.68f, 0.68f);
                Widgets.Label(new Rect(0f, y, view.width, 24f),
                    $"{(on ? "✓" : "○")} {syn.key.Translate()}");
                GUI.color = Color.white;
                y += 26f;
            }

            Widgets.EndScrollView();
        }

        private void DrawSystemTab(Rect rect, GameComponent_ConcordanceV9 gc, ConcordanceV9Settings cfg)
        {
            Rect view = new Rect(0f, 0f, rect.width - 20f, 480f);
            Widgets.BeginScrollView(rect, ref rightScroll, view);
            Listing_Standard ls = new Listing_Standard();
            ls.Begin(view);

            ls.Label("MOC_V9_Sys_Version".Translate(gc.saveSchemaVersion, "9.0.0-alpha.11"));
            ls.Label("MOC_V9_Sys_Modules".Translate(cfg.CountEnabled(), ConcordanceV9Settings.Catalog.Length, cfg.CountImplementedActive()));
            ls.Label("MOC_V9_Sys_Migration".Translate(string.IsNullOrEmpty(gc.lastMigrationNote) ? "-" : gc.lastMigrationNote));
            ls.GapLine(8f);
            ls.CheckboxLabeled("MOC_V9_Sys_Profiler".Translate(), ref cfg.developerProfiler);
            ls.Label("MOC_V9_Sys_ProfilerStats".Translate(
                gc.TotalRareTicks,
                gc.CachedMageCount,
                gc.LastTickMs.ToString("0.000"),
                gc.MaxTickMs.ToString("0.000"),
                gc.PrunedRecordsTotal));
            ls.Gap(8f);
            if (ls.ButtonText("MOC_V9_Sys_OpenModSettings".Translate()))
            {
                Find.WindowStack.Add(new Dialog_ConcordanceV9Modules(cfg));
            }
            if (ls.ButtonText("MOC_V9_Sys_RunCleanup".Translate()))
            {
                gc.PruneOrphanedRecords();
                gc.InvalidateMageCache();
            }

            ls.End();
            Widgets.EndScrollView();
        }

        private static void OpenPresetFloatMenu(ConcordanceV9Settings cfg)
        {
            var options = new List<FloatMenuOption>();
            foreach (ConcordanceV9Preset p in Enum.GetValues(typeof(ConcordanceV9Preset)))
            {
                if (p == ConcordanceV9Preset.Custom) continue;
                ConcordanceV9Preset captured = p;
                options.Add(new FloatMenuOption(("MOC_V9_Preset_" + captured).Translate(), () => cfg.ApplyPreset(captured)));
            }
            Find.WindowStack.Add(new FloatMenu(options));
        }
    }

    /// <summary>Full 38-category modular settings dialog with presets, dependencies, and restart warnings.</summary>
    public class Dialog_ConcordanceV9Modules : Window
    {
        private readonly ConcordanceV9Settings cfg;
        private Vector2 scrollPos;

        public override Vector2 InitialSize =>
            new Vector2(Mathf.Min(920f, UI.screenWidth - 40f), Mathf.Min(700f, UI.screenHeight - 60f));

        public Dialog_ConcordanceV9Modules(ConcordanceV9Settings settings)
        {
            cfg = settings ?? new ConcordanceV9Settings();
            doCloseX = true;
            forcePause = false;
            absorbInputAroundWindow = false;
            resizeable = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width - 230f, 30f),
                "MOC_V9_Settings_Title".Translate(cfg.CountEnabled(), ConcordanceV9Settings.Catalog.Length));
            Text.Font = GameFont.Small;

            if (Widgets.ButtonText(new Rect(inRect.xMax - 220f, inRect.y + 2f, 218f, 26f),
                    "MOC_V9_Preset_Badge".Translate(("MOC_V9_Preset_" + cfg.activePreset).Translate())))
            {
                var opts = new List<FloatMenuOption>();
                foreach (ConcordanceV9Preset p in Enum.GetValues(typeof(ConcordanceV9Preset)))
                {
                    if (p == ConcordanceV9Preset.Custom) continue;
                    ConcordanceV9Preset cap = p;
                    opts.Add(new FloatMenuOption(("MOC_V9_Preset_" + cap).Translate(), () => cfg.ApplyPreset(cap)));
                }
                Find.WindowStack.Add(new FloatMenu(opts));
            }

            float top = inRect.y + 36f;
            if (cfg.PendingRestart)
            {
                GUI.color = new Color(0.98f, 0.80f, 0.35f);
                Widgets.Label(new Rect(inRect.x, top, inRect.width, 22f), "MOC_V9_Settings_RestartWarn".Translate());
                GUI.color = Color.white;
                top += 24f;
            }

            Rect outer = new Rect(inRect.x, top, inRect.width, inRect.height - (top - inRect.y) - 6f);
            float height = 180f + ConcordanceV9Settings.Catalog.Length * 32f;
            Rect view = new Rect(0f, 0f, outer.width - 20f, height);

            Widgets.BeginScrollView(outer, ref scrollPos, view);
            Listing_Standard ls = new Listing_Standard();
            ls.Begin(view);

            ls.Label("MOC_V9_Bal_Recovery".Translate(cfg.manaRecoveryMultiplier.ToString("0.00")));
            cfg.manaRecoveryMultiplier = Mathf.Clamp(ls.Slider(cfg.manaRecoveryMultiplier, 0.1f, 3.0f), 0.1f, 3.0f);
            ls.Label("MOC_V9_Bal_Aging".Translate(cfg.agingRateMultiplier.ToString("0.00")));
            cfg.agingRateMultiplier = Mathf.Clamp(ls.Slider(cfg.agingRateMultiplier, 0.05f, 3.0f), 0.05f, 3.0f);
            ls.Label("MOC_V9_Bal_Strain".Translate(cfg.channelStrainMultiplier.ToString("0.00")));
            cfg.channelStrainMultiplier = Mathf.Clamp(ls.Slider(cfg.channelStrainMultiplier, 0f, 2.5f), 0f, 2.5f);
            ls.Label("MOC_V9_Bal_RepairCost".Translate(cfg.coreRepairCostMultiplier.ToString("0.00")));
            cfg.coreRepairCostMultiplier = Mathf.Clamp(ls.Slider(cfg.coreRepairCostMultiplier, 0.1f, 3.0f), 0.1f, 3.0f);
            ls.Label("MOC_V9_Bal_EvoPower".Translate(cfg.evolutionPowerMultiplier.ToString("0.00")));
            cfg.evolutionPowerMultiplier = Mathf.Clamp(ls.Slider(cfg.evolutionPowerMultiplier, 0.25f, 2.5f), 0.25f, 2.5f);
            ls.CheckboxLabeled("MOC_V9_Settings_SandboxEvo".Translate(), ref cfg.enableExperimentalSandboxEvolution);
            ls.GapLine(8f);

            for (int i = 0; i < ConcordanceV9Settings.Catalog.Length; i++)
            {
                var meta = ConcordanceV9Settings.Catalog[i];
                bool cur = cfg.GetRaw(meta.module);
                bool next = cur;
                string tag = meta.Implemented ? $"[{meta.implementedTag}]" : "MOC_V9_Badge_Roadmap".Translate().ToString();
                if (meta.requiresRestart) tag += " [R]";
                string label = $"{i + 1:00}. {("MOC_V9_Mod_" + meta.key).Translate()}  {tag}";

                ls.CheckboxLabeled(label, ref next);
                if (next != cur) cfg.SetRaw(meta.module, next);

                if (next && cfg.HasMissingDependency(meta.module, out ConcordanceV9Module missing))
                {
                    GUI.color = new Color(0.95f, 0.50f, 0.40f);
                    ls.Label("MOC_V9_Settings_DepWarn".Translate(("MOC_V9_Mod_" + ConcordanceV9Settings.GetMeta(missing).key).Translate()));
                    GUI.color = Color.white;
                }
                if (next && !ConcordanceV9DLC.IsActive(meta.requiredDlcPackageId))
                {
                    GUI.color = new Color(0.85f, 0.72f, 0.40f);
                    ls.Label("MOC_V9_Settings_DlcWarn".Translate(meta.requiredDlcPackageId));
                    GUI.color = Color.white;
                }
            }

            ls.End();
            Widgets.EndScrollView();
        }
    }
}
