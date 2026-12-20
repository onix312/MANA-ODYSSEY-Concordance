using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using HarmonyLib;
using ManaOdyssey;
using ManaOdyssey.Core;
using ManaOdyssey.Council;
using ManaOdyssey.Dev;
using ManaOdyssey.Hud;
using ManaOdyssey.Variants;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ManaOdysseyConcordance
{
    [StaticConstructorOnStartup]
    public static class ConcordanceHarmonyBoot
    {
        private static readonly Harmony harmony = new Harmony("Onix.ManaOdyssey.Concordance");
        private static readonly Dictionary<string, Texture2D> spellIconCache = new Dictionary<string, Texture2D>();
        private static readonly Dictionary<string, bool> spellIconMissing = new Dictionary<string, bool>();

        // --- Grimoire Scroll State ---
        private sealed class ScrollState
        {
            public float Offset;
            public float MaxOffset;
            public float SavedDy;
            public bool GroupActive;
        }
        private static readonly ConditionalWeakTable<Window_Grimoire, ScrollState> grimoireScroll =
            new ConditionalWeakTable<Window_Grimoire, ScrollState>();

        private static FieldInfo f_Grimoire_dy;
        private static FieldInfo f_Grimoire_s;
        private static FieldInfo f_Grimoire_mouse;
        private static FieldInfo f_Grimoire_columns;
        private static FieldInfo f_Column_fams;

        static ConcordanceHarmonyBoot()
        {
            try
            {
                // 1. Register all 10 new affinities into Affinities.Build()
                MethodInfo buildAff = AccessTools.Method(typeof(Affinities), "Build");
                if (buildAff != null)
                {
                    harmony.Patch(buildAff, postfix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Postfix_AffinitiesBuild)));
                }
                else
                {
                    Log.Warning($"{ConcordanceMod.LogPrefix} Could not find Affinities.Build; trying direct cache refresh.");
                }

                // Reset lazy caches in case GrimoireAtStartup ran before us!
                RefreshAffinityCaches();

                // 2. Custom Grimoire medallion art loader (GrimoireArt is internal in AManaOdyssey)
                Type grimoireArtType = AccessTools.TypeByName("ManaOdyssey.Hud.GrimoireArt");
                MethodInfo grimoireMake = grimoireArtType != null ? AccessTools.Method(grimoireArtType, "Make") : null;
                if (grimoireMake != null)
                {
                    harmony.Patch(grimoireMake, prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_GrimoireArtMake)));
                }

                // 3. Custom Spell icons (both Magic Tree and Cast Gizmo bar)
                MethodInfo baked = AccessTools.Method(typeof(SpellIcons), nameof(SpellIcons.Baked));
                if (baked != null)
                {
                    harmony.Patch(baked, prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_SpellIconsBaked)));
                }
                MethodInfo devIcon = AccessTools.Method(typeof(DevMagicIcons), nameof(DevMagicIcons.For));
                if (devIcon != null)
                {
                    harmony.Patch(devIcon, prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_DevMagicIconsFor)));
                }

                // 4. Custom TreeLook color palettes for our 10 schools (TreeLook is internal in AManaOdyssey)
                Type treeLookType = AccessTools.TypeByName("ManaOdyssey.Hud.TreeLook");
                ConstructorInfo treeLookCtor = treeLookType != null ? AccessTools.Constructor(treeLookType, new[] { typeof(string) }) : null;
                if (treeLookCtor != null)
                {
                    harmony.Patch(treeLookCtor, postfix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Postfix_TreeLookCtor)));
                }

                // 5. Window_Grimoire vertical column scrolling (>7 rows in a column)
                f_Grimoire_dy = AccessTools.Field(typeof(Window_Grimoire), "dy");
                f_Grimoire_s = AccessTools.Field(typeof(Window_Grimoire), "s");
                f_Grimoire_mouse = AccessTools.Field(typeof(Window_Grimoire), "mouse");
                f_Grimoire_columns = AccessTools.Field(typeof(Window_Grimoire), "columns");
                Type colType = AccessTools.Inner(typeof(Window_Grimoire), "Column");
                f_Column_fams = colType != null ? AccessTools.Field(colType, "fams") : null;

                MethodInfo drawCols = AccessTools.Method(typeof(Window_Grimoire), "DrawColumns");
                MethodInfo handleEv = AccessTools.Method(typeof(Window_Grimoire), "Handle");
                MethodInfo controlAt = AccessTools.Method(typeof(Window_Grimoire), "ControlAt");

                if (drawCols != null && handleEv != null && controlAt != null && f_Grimoire_dy != null && f_Grimoire_s != null && f_Grimoire_mouse != null)
                {
                    harmony.Patch(drawCols,
                        prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_GrimoireDrawColumns)),
                        postfix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Postfix_GrimoireDrawColumns)));
                    harmony.Patch(handleEv, prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_GrimoireHandle)));
                    harmony.Patch(controlAt, prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_GrimoireControlAt)));
                }

                // 6. Magic Council Notoriety mitigation (Contraband Hood & Licensed Mage)
                MethodInfo raise = AccessTools.Method(typeof(GameComponent_Notoriety), nameof(GameComponent_Notoriety.Raise));
                if (raise != null)
                {
                    harmony.Patch(raise, prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_NotorietyRaise)));
                }

                // 7. Vow of Mercy (Oath school) — convert melee/spell strikes to blunt non-lethal
                MethodInfo preApplyDmg = AccessTools.Method(typeof(Pawn), nameof(Pawn.PreApplyDamage));
                if (preApplyDmg != null)
                {
                    harmony.Patch(preApplyDmg, prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_PawnPreApplyDamage)));
                }

                // 8. Real Magic Council registration hook (chained cleanly with any other addon)
                var prevReg = GameComponent_Notoriety.RegisteredElsewhere;
                GameComponent_Notoriety.RegisteredElsewhere = p =>
                    (prevReg != null && prevReg(p)) || AwakeningAndControlUtil.IsRegisteredWithConcordance(p);

                // 9. Exclude Capture-Marked pawns from colonist AUTO-fire (manual Attack orders still work!)
                MethodInfo bestTarget = AccessTools.Method(typeof(AttackTargetFinder), nameof(AttackTargetFinder.BestAttackTarget));
                if (bestTarget != null)
                {
                    harmony.Patch(bestTarget, prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_BestAttackTarget)));
                }

                // 10. Show live Resolve % in enemy inspect string for tactical Restraint capture gameplay
                MethodInfo inspectStr = AccessTools.Method(typeof(Pawn), nameof(Pawn.GetInspectString));
                if (inspectStr != null)
                {
                    harmony.Patch(inspectStr, postfix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Postfix_PawnGetInspectString)));
                }

                // 11. V4 (#1): Map MOC_Spell_<Parent>_X inside MagicTree.SpellIn for all 48 Divergent variants!
                MethodInfo spellIn = AccessTools.Method(typeof(MagicTree), "SpellIn", new[] { typeof(string), typeof(string) });
                if (spellIn != null)
                {
                    harmony.Patch(spellIn, postfix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Postfix_MagicTreeSpellIn)));
                }

                // 12. V4 (#2/#25): Record spell casts for Living Staff XP & Cross-School Combos
                MethodInfo notifyCast = AccessTools.Method(typeof(CompManaCore), nameof(CompManaCore.Notify_SpellCast));
                if (notifyCast != null)
                {
                    harmony.Patch(notifyCast, postfix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Postfix_NotifySpellCast)));
                }

                // 13. V4 (#7): Overhead Resolve bar above wavering hostile humans
                MethodInfo overlay = AccessTools.Method(typeof(PawnUIOverlay), nameof(PawnUIOverlay.DrawPawnGUIOverlay));
                if (overlay != null)
                {
                    harmony.Patch(overlay, postfix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Postfix_DrawPawnGUIOverlay)));
                }

                // 14. V4 (#20/#56) + V7 (#13 Dynasty / #28 Charter): Battle Echo, karma, inheritance
                MethodInfo killM = AccessTools.Method(typeof(Pawn), nameof(Pawn.Kill));
                if (killM != null)
                {
                    harmony.Patch(killM, prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_PawnKill)));
                }

                // 15. V7 (#11 Archmage Bluff / #26 Enemy Defeat Counter-Memory)
                MethodInfo raidExec = AccessTools.Method(typeof(IncidentWorker_RaidEnemy), "TryExecuteWorker");
                if (raidExec != null)
                {
                    harmony.Patch(raidExec,
                        prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_RaidEnemy)),
                        postfix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Postfix_RaidEnemy)));
                }

                // 16. V9 Stage 4 (#10 Interrupted Casting)
                MethodInfo spellCancel = AccessTools.Method(typeof(SpellRun), nameof(SpellRun.Cancel));
                if (spellCancel != null)
                {
                    harmony.Patch(spellCancel, postfix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Postfix_SpellRunCancel)));
                }

                // 17. V9 Stage 5 (#14 Hostile Spell Interception)
                MethodInfo spellRelease = AccessTools.Method(typeof(SpellRun), nameof(SpellRun.Release));
                if (spellRelease != null)
                {
                    harmony.Patch(spellRelease, prefix: new HarmonyMethod(typeof(ConcordanceHarmonyBoot), nameof(Prefix_SpellRunRelease)));
                }

                Log.Message($"{ConcordanceMod.LogPrefix} Loaded 18 schools + 54 Divergents + V7 FINAL (Epochs/Charter/SmartAI/Megaprojects), Harmony patches active.");
            }
            catch (Exception e)
            {
                Log.Error($"{ConcordanceMod.LogPrefix} Initialization failed: {e}");
            }
        }

        private static void RefreshAffinityCaches()
        {
            try
            {
                FieldInfo fAll = AccessTools.Field(typeof(Affinities), "all");
                if (fAll != null) fAll.SetValue(null, null);

                FieldInfo fBookAll = AccessTools.Field(typeof(AffinityBook), "all");
                FieldInfo fBookByKey = AccessTools.Field(typeof(AffinityBook), "byKey");
                if (fBookAll != null) fBookAll.SetValue(null, null);
                if (fBookByKey != null) fBookByKey.SetValue(null, null);

                // Force rebuild now so Harmony postfix populates our 10 schools immediately.
                _ = Affinities.All;
                _ = AffinityBook.All;
            }
            catch (Exception e)
            {
                Log.Error($"{ConcordanceMod.LogPrefix} Failed refreshing Affinity caches: {e}");
            }
        }

        // --- 1. Affinities Injection ---
        private static void Postfix_AffinitiesBuild(ref Affinities.Info[] __result)
        {
            if (__result == null) return;
            var list = new List<Affinities.Info>(__result);
            foreach (ConcordanceAffinities.Spec s in ConcordanceAffinities.All)
            {
                if (list.Any(a => a.key == s.Key)) continue;
                list.Add(new Affinities.Info
                {
                    key = s.Key,
                    kind = s.Kind,
                    color = s.Color,
                    weight = s.Weight,
                    parent = null
                });
            }
            __result = list.ToArray();
        }

        // --- 2. Custom Grimoire Medallion Loader ---
        private static bool Prefix_GrimoireArtMake(object __instance)
        {
            try
            {
                FieldInfo fKey = AccessTools.Field(__instance.GetType(), "key");
                string key = fKey?.GetValue(__instance) as string;
                if (!ConcordanceAffinities.IsOurs(key) || ConcordanceMod.Pack == null) return true;

                string path = Path.Combine(ConcordanceMod.Pack.RootDir, "UI", "Concordance", "Medallions", key + ".png");
                if (!File.Exists(path)) return true;

                VariantLook.Pixels px = AffinityVariantDef.ReadPixels(path);
                if (px == null) return true;

                AccessTools.Field(__instance.GetType(), "pixels")?.SetValue(__instance, px);

                FieldInfo fMade = AccessTools.Field(__instance.GetType(), "made");
                bool made = fMade != null && (bool)fMade.GetValue(__instance);
                if (!made)
                {
                    fMade?.SetValue(__instance, true);
                    PropertyInfo pReady = AccessTools.Property(__instance.GetType(), "Ready");
                    pReady?.SetValue(__instance, true, null);
                }
                return false;
            }
            catch (Exception e)
            {
                Log.ErrorOnce($"{ConcordanceMod.LogPrefix} Medallion load failed: {e.Message}", 0x51C0DE11);
                return true;
            }
        }

        // --- 3. Custom Spell Icons Loader ---
        private static bool Prefix_SpellIconsBaked(SpellDef spell, ref Lod __result)
        {
            if (spell != null && ConcordanceAffinities.IsOurs(spell.affinity))
            {
                __result = null;
                return false;
            }
            return true;
        }

        private static bool Prefix_DevMagicIconsFor(SpellDef spell, ref Texture __result)
        {
            if (spell == null || !ConcordanceAffinities.IsOurs(spell.affinity)) return true;
            if (spellIconCache.TryGetValue(spell.defName, out Texture2D cached) && cached != null)
            {
                __result = cached;
                return false;
            }
            if (spellIconMissing.ContainsKey(spell.defName) || ConcordanceMod.Pack == null) return true;

            string path = Path.Combine(ConcordanceMod.Pack.RootDir, "UI", "Concordance", "SpellIcons", spell.defName + ".png");
            if (!File.Exists(path))
            {
                spellIconMissing[spell.defName] = true;
                return true;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                var tex = new Texture2D(2, 2, TextureFormat.RGBA32, false)
                {
                    name = spell.defName,
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear
                };
                if (tex.LoadImage(bytes))
                {
                    spellIconCache[spell.defName] = tex;
                    __result = tex;
                    return false;
                }
                UnityEngine.Object.Destroy(tex);
            }
            catch (Exception e)
            {
                Log.WarningOnce($"{ConcordanceMod.LogPrefix} Spell icon load error for {spell.defName}: {e.Message}", spell.defName.GetHashCode());
            }
            spellIconMissing[spell.defName] = true;
            return true;
        }

        // --- 4. TreeLook Palette Injection ---
        private static void Postfix_TreeLookCtor(object __instance, string affinity)
        {
            ConcordanceAffinities.Spec spec = ConcordanceAffinities.Get(affinity);
            if (spec == null) return;
            try
            {
                Type t = __instance.GetType();
                Color p = spec.Color;
                Color u = Color.Lerp(p, Color.white, 0.42f);
                Color f = Color.Lerp(p, Color.white, 0.78f);
                Color.RGBToHSV(p, out float h, out float sat, out _);
                Color night = Color.HSVToRGB(h, Mathf.Min(0.55f, sat * 0.8f), 0.06f);
                Color dark = Color.Lerp(p, Color.black, 0.28f);
                Color gold = new Color(246f / 255f, 226f / 255f, 172f / 255f, 1f);
                Color other = Color.HSVToRGB((h + 0.916f) % 1f, Mathf.Min(0.5f, sat * 0.7f), 0.35f);

                AccessTools.Field(t, "pool")?.SetValue(__instance, p);
                AccessTools.Field(t, "pulse")?.SetValue(__instance, u);
                AccessTools.Field(t, "flash")?.SetValue(__instance, f);
                AccessTools.Field(t, "night")?.SetValue(__instance, night);

                Color[] sky =
                {
                    Color.HSVToRGB(h, Mathf.Min(0.5f, sat * 0.75f), 0.045f),
                    Color.HSVToRGB(h, Mathf.Min(0.6f, sat * 0.85f), 0.12f),
                    Color.HSVToRGB(h, Mathf.Min(0.7f, sat * 0.95f), 0.22f)
                };
                AccessTools.Field(t, "sky")?.SetValue(__instance, sky);

                float[][] clouds =
                {
                    new[] { 0.2f, 0.78f, 640f, p.r * 255f, p.g * 255f, p.b * 255f, 0.17f, 0.00011f },
                    new[] { 0.72f, 0.3f, 720f, u.r * 255f, u.g * 255f, u.b * 255f, 0.10f, 0.00008f },
                    new[] { 0.5f, 1.06f, 780f, dark.r * 255f, dark.g * 255f, dark.b * 255f, 0.22f, 0.00006f },
                    new[] { 0.9f, 0.85f, 480f, gold.r * 255f, gold.g * 255f, gold.b * 255f, 0.06f, 0.00013f },
                    new[] { 0.34f, 0.12f, 520f, other.r * 255f, other.g * 255f, other.b * 255f, 0.10f, 0.00009f }
                };
                AccessTools.Field(t, "clouds")?.SetValue(__instance, clouds);

                Color linkOff = Color.Lerp(u, new Color(0.58f, 0.58f, 0.58f), 0.45f);
                linkOff.a = 0.24f;
                AccessTools.Field(t, "linkOff")?.SetValue(__instance, linkOff);
                AccessTools.Field(t, "linkRoot")?.SetValue(__instance, p);
                AccessTools.Field(t, "linkMid")?.SetValue(__instance, u);
                AccessTools.Field(t, "linkTop")?.SetValue(__instance, gold);
                AccessTools.Field(t, "flow")?.SetValue(__instance, f);

                Color haloLit = u; haloLit.a = 0.6f;
                AccessTools.Field(t, "haloLit")?.SetValue(__instance, haloLit);
                AccessTools.Field(t, "disc")?.SetValue(__instance, Color.HSVToRGB(h, Mathf.Min(0.55f, sat * 0.8f), 0.24f));
                AccessTools.Field(t, "discLit")?.SetValue(__instance, Color.Lerp(p, Color.black, 0.22f));
                AccessTools.Field(t, "discOff")?.SetValue(__instance, Color.HSVToRGB(h, 0.15f, 0.15f));
                AccessTools.Field(t, "discKey")?.SetValue(__instance, Color.Lerp(p, Color.black, 0.5f));
                AccessTools.Field(t, "discKeyLit")?.SetValue(__instance, u);
                AccessTools.Field(t, "keyGem")?.SetValue(__instance, p);
                AccessTools.Field(t, "glyph")?.SetValue(__instance, new[] { p, u, f, gold });
                AccessTools.Field(t, "embers")?.SetValue(__instance, true);
            }
            catch (Exception e)
            {
                Log.WarningOnce($"{ConcordanceMod.LogPrefix} TreeLook styling skipped for {affinity}: {e.Message}", affinity.GetHashCode());
            }
        }

        // --- 5. Window_Grimoire Vertical Column Scrolling ---
        private const float ColTop = 170f;
        private const float HeadH = 106f;
        private const float RowH = 112f;
        private const float VisibleBottom = 970f; // leaves margin above bottom key legend / window border

        private static ScrollState GetScroll(Window_Grimoire win)
        {
            if (!grimoireScroll.TryGetValue(win, out ScrollState st))
            {
                st = new ScrollState();
                grimoireScroll.Add(win, st);
            }
            return st;
        }

        private static void ComputeMaxScroll(Window_Grimoire win, ScrollState st)
        {
            float maxRows = 0f;
            if (f_Grimoire_columns?.GetValue(win) is System.Collections.IList cols && f_Column_fams != null)
            {
                for (int i = 0; i < cols.Count; i++)
                {
                    if (f_Column_fams.GetValue(cols[i]) is System.Collections.IList fams)
                        maxRows = Mathf.Max(maxRows, fams.Count);
                }
            }
            float contentH = HeadH + maxRows * RowH + 40f;
            float viewH = VisibleBottom - ColTop;
            st.MaxOffset = Mathf.Max(0f, contentH - viewH);
            st.Offset = Mathf.Clamp(st.Offset, 0f, st.MaxOffset);
        }

        private static void Prefix_GrimoireDrawColumns(Window_Grimoire __instance)
        {
            if (!ConcordanceMod.Settings.enableGrimoireScroll) return;
            ScrollState st = GetScroll(__instance);
            ComputeMaxScroll(__instance, st);
            st.GroupActive = false;
            if (st.MaxOffset <= 0.5f) return;

            float s = (float)f_Grimoire_s.GetValue(__instance);
            float dy = (float)f_Grimoire_dy.GetValue(__instance);
            st.SavedDy = dy;

            float clipTop = (ColTop + dy) * s;
            float clipH = (VisibleBottom - ColTop) * s;
            GUI.BeginGroup(new Rect(0f, clipTop, 1410f * s, clipH));
            st.GroupActive = true;
            f_Grimoire_dy.SetValue(__instance, -ColTop - st.Offset);
        }

        private static void Postfix_GrimoireDrawColumns(Window_Grimoire __instance)
        {
            if (!ConcordanceMod.Settings.enableGrimoireScroll) return;
            ScrollState st = GetScroll(__instance);
            if (!st.GroupActive) return;

            GUI.EndGroup();
            st.GroupActive = false;
            f_Grimoire_dy.SetValue(__instance, st.SavedDy);

            if (st.MaxOffset > 0.5f)
            {
                float s = (float)f_Grimoire_s.GetValue(__instance);
                float trackX = 1396f * s;
                float trackY = (ColTop + st.SavedDy + 10f) * s;
                float trackH = (VisibleBottom - ColTop - 20f) * s;
                float viewH = VisibleBottom - ColTop;
                float thumbH = Mathf.Max(36f * s, trackH * (viewH / (viewH + st.MaxOffset)));
                float thumbY = trackY + (trackH - thumbH) * (st.Offset / st.MaxOffset);

                Color old = GUI.color;
                GUI.color = new Color(0.85f, 0.72f, 0.47f, 0.16f);
                GUI.DrawTexture(new Rect(trackX, trackY, 6f * s, trackH), BaseContent.WhiteTex);
                GUI.color = new Color(0.95f, 0.86f, 0.65f, 0.55f);
                GUI.DrawTexture(new Rect(trackX, thumbY, 6f * s, thumbH), BaseContent.WhiteTex);
                GUI.color = old;
            }
        }

        private static bool Prefix_GrimoireHandle(Window_Grimoire __instance, Event ev)
        {
            if (!ConcordanceMod.Settings.enableGrimoireScroll || ev.type != EventType.ScrollWheel) return true;
            ScrollState st = GetScroll(__instance);
            ComputeMaxScroll(__instance, st);
            if (st.MaxOffset <= 0.5f) return true;

            Vector2 mouse = (Vector2)f_Grimoire_mouse.GetValue(__instance);
            float dy = (float)f_Grimoire_dy.GetValue(__instance);
            if (mouse.x < 1410f && mouse.y >= ColTop + dy && mouse.y <= VisibleBottom + dy)
            {
                st.Offset = Mathf.Clamp(st.Offset + Mathf.Clamp(ev.delta.y, -6f, 6f) * 48f, 0f, st.MaxOffset);
                ev.Use();
                return false;
            }
            return true;
        }

        private static void Prefix_GrimoireControlAt(Window_Grimoire __instance, ref Vector2 at)
        {
            if (!ConcordanceMod.Settings.enableGrimoireScroll) return;
            ScrollState st = GetScroll(__instance);
            if (st.Offset <= 0.1f && st.MaxOffset <= 0.5f) return;

            float dy = (float)f_Grimoire_dy.GetValue(__instance);
            if (at.x < 1410f)
            {
                // Keep clicks on the Mana medallion (above ColTop) untouched
                if (at.y < ColTop + dy) return;
                // Outside bottom clip: push offscreen so hidden nodes aren't clicked
                if (at.y > VisibleBottom + dy)
                {
                    at.y = -9999f;
                    return;
                }
                at.y += st.Offset;
            }
        }

        // --- 6. Magic Council Notoriety Mitigation ---
        private static void Prefix_NotorietyRaise(Pawn by, ref float stars)
        {
            if (by == null || stars <= 0f) return;
            try
            {
                if (ConcordanceMod.Settings.contrabandHoodReducesHeat && by.apparel?.WornApparel != null)
                {
                    foreach (Apparel a in by.apparel.WornApparel)
                    {
                        if (a.def.defName == "MOC_Apparel_ContrabandHood")
                        {
                            stars *= ConcordanceMod.Settings.contrabandHoodFactor;
                            break;
                        }
                    }
                }
                if (by.Map != null && GameComponent_ConcordanceStorageNet.Self?.HasActiveMirageStash(by.Map) == true)
                {
                    stars *= 0.80f;
                }
                // Licensed mages emit slightly less ambient suspicion for minor infractions
                HediffDef lic = ConcordanceDefOf.MOC_LicensedMage;
                if (lic != null && by.health?.hediffSet?.HasHediff(lic) == true && stars < 1.5f)
                {
                    stars *= 0.85f;
                }

                // Biotech Quiet Aura gene reduces Council detection
                if (ModsConfig.BiotechActive && by.genes != null)
                {
                    GeneDef quiet = DefDatabase<GeneDef>.GetNamedSilentFail("MOC_Gene_QuietAura");
                    if (quiet != null && by.genes.HasActiveGene(quiet)) stars *= 0.72f;
                }

                // Ideology Illegal Magic precepts shift notoriety sensitivity
                if (ModsConfig.IdeologyActive && by.Ideo != null)
                {
                    PreceptDef pForb = DefDatabase<PreceptDef>.GetNamedSilentFail("MOC_Precept_IllegalMagic_Forbidden");
                    PreceptDef pTol = DefDatabase<PreceptDef>.GetNamedSilentFail("MOC_Precept_IllegalMagic_Tolerated");
                    PreceptDef pSac = DefDatabase<PreceptDef>.GetNamedSilentFail("MOC_Precept_IllegalMagic_Sacred");
                    if (pForb != null && by.Ideo.HasPrecept(pForb)) stars *= 1.25f;
                    else if (pSac != null && by.Ideo.HasPrecept(pSac)) stars *= 0.60f;
                    else if (pTol != null && by.Ideo.HasPrecept(pTol)) stars *= 0.85f;
                }

                // V4 (#9): Amulet of Quiet Pulse shields an unregistered mage from detection
                ThingDef quietAmulet = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_Amulet_QuietPulse");
                if (quietAmulet != null && by.apparel?.WornApparel?.Any(a => a.def == quietAmulet) == true)
                {
                    stars *= 0.25f;
                }

                // V4 (#13): Quiet Mana seasonal event lowers Council heat build-up
                if (GameComponent_ConcordanceV4.Self?.currentSeasonEvent == 1)
                {
                    stars *= 0.70f;
                }
            }
            catch
            {
                // Safe guard
            }
        }

        // --- 7. Vow of Mercy & Lifelink Damage Handling ---
        private static bool Prefix_PawnPreApplyDamage(Pawn __instance, ref DamageInfo dinfo, out bool absorbed)
        {
            absorbed = false;
            try
            {
                // Vow of Mercy: caster's non-burn melee/spell damage becomes non-lethal anesthetic stun
                Pawn instigator = dinfo.Instigator as Pawn;
                if (instigator != null && instigator != __instance && dinfo.Def != DamageDefOf.Stun && dinfo.Def != DamageDefOf.EMP)
                {
                    HediffDef vow = ConcordanceDefOf.MOC_VowOfMercy;
                    if (vow != null && instigator.health?.hediffSet?.HasHediff(vow) == true && dinfo.Amount > 0f)
                    {
                        AwakeningAndControlUtil.ApplySedation(__instance, Mathf.Clamp(dinfo.Amount * 0.016f, 0.08f, 0.35f) * ConcordanceMod.Settings.nonLethalSedatePower);
                        dinfo.SetAmount(dinfo.Amount * 0.25f);
                        dinfo.SetIgnoreArmor(false);
                        if (dinfo.Def.harmsHealth)
                        {
                            dinfo = new DamageInfo(DamageDefOf.Stun, Mathf.Max(6f, dinfo.Amount * 1.4f), 0f, dinfo.Angle, dinfo.Instigator, dinfo.HitPart, dinfo.Weapon);
                        }
                    }
                }

                // Record trauma cell for Dream ReplayFear & penalize breaking truce on surrendering enemy
                GameComponent_Concordance gc = GameComponent_Concordance.Self;
                if (gc != null && __instance.Spawned)
                {
                    gc.RecordTraumaCell(__instance, __instance.Position);
                    if (instigator != null && instigator.Faction == Faction.OfPlayer && __instance.Faction != null
                        && ConcordanceDefOf.MOC_Surrendering != null && __instance.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_Surrendering) == true)
                    {
                        gc.AdjustWordRep(__instance.Faction, -10f);
                    }

                    // Convoy Shield absorbs first ranged shot from the guarded angle
                    if (gc.TryAbsorbConvoyShield(__instance, dinfo))
                    {
                        absorbed = true;
                        return false;
                    }

                    // Hold-Ground / Stay-By-Caster Oath reduces incoming damage
                    if (gc.HasActiveHoldOath(__instance))
                    {
                        dinfo.SetAmount(dinfo.Amount * 0.80f);
                    }
                }

                // Matte Mirror Facet nearby can intercept ranged attacks
                if (dinfo.Weapon != null && dinfo.Weapon.IsRangedWeapon && __instance.Map != null)
                {
                    ThingDef mDef = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_MirrorFacet");
                    if (mDef != null)
                    {
                        Thing matte = __instance.Map.listerThings.ThingsOfDef(mDef)
                            .FirstOrDefault(m => !m.Destroyed && m.Position.DistanceTo(__instance.Position) <= 3.0f
                                && m.TryGetComp<CompMirrorFacet>()?.mode == "Matte");
                        if (matte != null && Rand.Chance(0.55f))
                        {
                            FleckMaker.ThrowLightningGlow(matte.DrawPos, matte.Map, 1.3f);
                            absorbed = true;
                            return false;
                        }
                    }
                }

                // Lifelink damage redirection for protected pawns
                if (dinfo.Amount > 2f && __instance.Map != null)
                {
                    if (gc != null && gc.TryRedirectLifelink(__instance, dinfo, out float reduced))
                    {
                        dinfo.SetAmount(reduced);
                    }
                }
            }
            catch
            {
                // Never disrupt core damage pipeline
            }
            return true;
        }

        // --- 9. Exclude Capture-Marked targets from automatic colonist firing ---
        private static void Prefix_BestAttackTarget(IAttackTargetSearcher searcher, ref Predicate<Thing> validator)
        {
            if (!(searcher?.Thing is Pawn p) || !p.IsColonist) return;
            HediffDef mark = ConcordanceDefOf.MOC_CaptureMark;
            if (mark == null) return;
            Predicate<Thing> orig = validator;
            validator = t =>
            {
                if (t is Pawn tp && tp.health?.hediffSet?.HasHediff(mark) == true) return false;
                return orig == null || orig(t);
            };
        }

        // --- 10. Display Resolve % inside enemy inspect pane ---
        private static void Postfix_PawnGetInspectString(Pawn __instance, ref string __result)
        {
            try
            {
                if (__instance == null || __instance.Dead || !__instance.Spawned || !__instance.RaceProps.Humanlike) return;
                if (!__instance.HostileTo(Faction.OfPlayer)) return;
                float res = ResolveUtility.ComputeResolve(__instance);
                string line = "MOC_Inspect_Resolve".Translate(Mathf.RoundToInt(res));
                __result = string.IsNullOrEmpty(__result) ? line : __result + "\n" + line;
            }
            catch
            {
                // Safe guard
            }
        }

        // --- 11. V4 (#1): Resolve MOC_Spell_<Parent>_X to PatchOperationVariants' MO_<Variant>_C_Spell_<Parent>_X ---
        private static void Postfix_MagicTreeSpellIn(MagicTree __instance, string defName, string parent, ref string __result)
        {
            try
            {
                if (parent == null || defName == null || __instance == null) return;
                string mocPrefix = "MOC_Spell_" + parent + "_";
                if (defName.StartsWith(mocPrefix))
                {
                    __result = "MO_" + __instance.affinity + "_" + defName.Substring(3);
                }
            }
            catch { }
        }

        // --- 12. V4 (#2/#25): Record Living Weapon casts & discover divergent usage ---
        private static bool Prefix_SpellRunRelease(SpellRun __instance)
        {
            try { return !ConcordanceV9Combat.TryInterceptHostileRelease(__instance); }
            catch (Exception ex)
            {
                Log.Warning(ConcordanceMod.LogPrefix + " V9 SpellRun.Release hook failed: " + ex.Message);
                return true;
            }
        }

        private static void Postfix_SpellRunCancel(SpellRun __instance)
        {
            try { ConcordanceV9MagicCraft.OnSpellCancelled(__instance); }
            catch (Exception ex) { Log.Warning(ConcordanceMod.LogPrefix + " V9 SpellRun.Cancel hook failed: " + ex.Message); }
        }

        private static void Postfix_NotifySpellCast(CompManaCore __instance, SpellDef spell)
        {
            try
            {
                if (!(__instance?.parent is Pawn caster) || spell == null) return;
                var v4 = GameComponent_ConcordanceV4.Self;
                if (v4 == null) return;
                if (caster.equipment?.Primary != null)
                    v4.RecordLivingWeaponCast(caster.equipment.Primary, caster);
                GameComponent_ConcordanceV7.Self?.RecordSpellUse(caster, spell);
                ConcordanceV9CoreMechanics.OnSpellCast(caster, spell);
                if (spell.affinity != null && DefDatabase<AffinityVariantDef>.GetNamedSilentFail(spell.affinity) != null)
                    v4.RegisterDivergent(spell.affinity);
                // If hostile human standing nearby took spell impact, tag for combos
                if (caster.Map != null && caster.IsColonist)
                {
                    Pawn nearestFoe = caster.Map.mapPawns.AllPawnsSpawned
                        .Where(x => !x.Dead && x.HostileTo(caster) && x.Position.DistanceTo(caster.Position) <= 22f)
                        .OrderBy(x => x.Position.DistanceTo(caster.Position)).FirstOrDefault();
                    if (nearestFoe != null)
                        v4.RecordSpellHitForCombo(caster, nearestFoe, spell.affinity);
                }
            }
            catch { }
        }

        // --- 13. V4 (#7): Overhead Resolve bar on live hostile humans ---
        private static FieldInfo f_OverlayPawn;
        private static void Postfix_DrawPawnGUIOverlay(PawnUIOverlay __instance)
        {
            try
            {
                if (ConcordanceMod.Settings?.showResolveBarsOverhead == false) return;
                if (f_OverlayPawn == null) f_OverlayPawn = AccessTools.Field(typeof(PawnUIOverlay), "pawn");
                Pawn p = f_OverlayPawn?.GetValue(__instance) as Pawn;
                if (p == null || p.Dead || !p.Spawned || !p.RaceProps.Humanlike || !p.HostileTo(Faction.OfPlayer)) return;
                float res = ResolveUtility.ComputeResolve(p);
                Vector2 pos = GenMapUI.LabelDrawPosFor(p, -0.55f);
                Rect bar = new Rect(pos.x - 22f, pos.y + 18f, 44f, 5f);
                Widgets.DrawBoxSolid(bar, new Color(0f, 0f, 0f, 0.55f));
                Color fill = res <= 35f ? new Color(0.35f, 0.92f, 0.65f) : (res <= 65f ? new Color(0.95f, 0.78f, 0.30f) : new Color(0.90f, 0.35f, 0.35f));
                Widgets.DrawBoxSolid(new Rect(bar.x + 1f, bar.y + 1f, (bar.width - 2f) * Mathf.Clamp01(res / 100f), bar.height - 2f), fill);
            }
            catch { }
        }

        // --- 14. V4 (#20/#56): Leave Battle Echo & update dynamic karma on kill ---
        private static void Prefix_PawnKill(Pawn __instance, DamageInfo? dinfo)
        {
            try
            {
                if (__instance == null || __instance.Map == null || !__instance.RaceProps.Humanlike) return;
                var v4 = GameComponent_ConcordanceV4.Self;
                if (v4 == null) return;
                v4.AddBattleEcho(__instance.Map, __instance.Position, 15f);
                if (__instance.HostileTo(Faction.OfPlayer))
                {
                    v4.enemiesKilledCount++;
                    GameComponent_ConcordanceV7.Self?.RecordFactionDefeat(__instance.Faction);
                }
                if (dinfo.HasValue && dinfo.Value.Instigator is Pawn killer && killer.IsColonist)
                    v4.ShiftKarma(killer, -4);
                var v7 = GameComponent_ConcordanceV7.Self;
                if (v7 != null)
                {
                    v7.HandleDynastyInheritance(__instance);
                    if (__instance.IsPrisonerOfColony && dinfo.HasValue && dinfo.Value.Instigator is Pawn exec && exec.IsColonist)
                        v7.OnCaptiveExecuted(__instance);
                }
            }
            catch { }
        }

        // --- 15. V7 (#11 Archmage Bluff & #26 Enemy Defeat Memory) ---
        private static bool Prefix_RaidEnemy(IncidentParms parms, ref bool __result)
        {
            try
            {
                var v7 = GameComponent_ConcordanceV7.Self;
                if (v7 == null || !v7.archmageBluffActive || parms == null) return true;
                if (parms.points > 0f && parms.points < 900f && Rand.Chance(0.55f))
                {
                    GameComponent_ConcordanceV4.Self?.AddLog("Блеф Архимага сработал! Малый отряд врагов испугался слухов и отступил.");
                    Messages.Message("Вражеский отряд отступил, поверив слухам об Архимаге!", MessageTypeDefOf.PositiveEvent, true);
                    __result = true;
                    return false;
                }
            }
            catch { }
            return true;
        }

        private static void Postfix_RaidEnemy(IncidentParms parms, bool __result)
        {
            try
            {
                if (!__result || parms?.target == null || !(parms.target is Map map)) return;
                var v7 = GameComponent_ConcordanceV7.Self;
                if (v7 == null || parms.faction == null) return;
                int losses = v7.GetFactionLosses(parms.faction);
                if (losses < 3) return;
                HediffDef shield = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_SwornShield");
                bool smoked = false;
                foreach (Pawn foe in map.mapPawns.AllPawnsSpawned.Where(x => x.Faction == parms.faction && !x.Dead))
                {
                    if (shield != null && !foe.health.hediffSet.HasHediff(shield))
                        AwakeningAndControlUtil.AddTimedHediff(foe, shield, 45f, 0.8f);
                    if (!smoked)
                    {
                        GasUtility.AddGas(foe.Position, map, GasType.BlindSmoke, 4.0f);
                        smoked = true;
                    }
                }
                GameComponent_ConcordanceV4.Self?.AddLog($"Враги ({parms.faction.Name}) помнят {losses} прошлых поражений — принесли дым и щиты!");
            }
            catch { }
        }
    }
}
