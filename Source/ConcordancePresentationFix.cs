using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using HarmonyLib;
using ManaOdyssey;
using ManaOdyssey.Hud;
using ManaOdyssey.Variants;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    [StaticConstructorOnStartup]
    public static class ConcordancePresentationFix
    {
        private static readonly Dictionary<string, Texture2D> Icons = new Dictionary<string, Texture2D>();
        private static readonly HashSet<string> Missing = new HashSet<string>();
        private static string AssetRoot
        {
            get
            {
                string root = ConcordanceMod.Pack.RootDir;
                string release = Path.Combine(root, "Release73");
                return Directory.Exists(release) ? release : root;
            }
        }

        static ConcordancePresentationFix()
        {
            var harmony = new Harmony("Onix.ManaOdyssey.Concordance.Presentation");
            harmony.Patch(AccessTools.Method(typeof(SpellIcons), nameof(SpellIcons.IsTile)),
                prefix: new HarmonyMethod(typeof(ConcordancePresentationFix), nameof(IsTile)));
            harmony.Patch(AccessTools.Method(typeof(SpellIcons), nameof(SpellIcons.Coloured)),
                prefix: new HarmonyMethod(typeof(ConcordancePresentationFix), nameof(Coloured)));
            LongEventHandler.ExecuteWhenFinished(ApplyRussianSpellText);
        }

        private static SpellDef ParentSpell(SpellDef spell)
        {
            if (spell == null || string.IsNullOrEmpty(spell.affinity) || string.IsNullOrEmpty(spell.defName)) return null;
            if (ConcordanceAffinities.IsOurs(spell.affinity)) return spell;
            var variant = DefDatabase<AffinityVariantDef>.GetNamedSilentFail(spell.affinity);
            if (variant == null || !ConcordanceAffinities.IsOurs(variant.parent)) return null;
            string name = spell.defName;
            string general = "MO_" + variant.defName + "_";
            string standard = "MO_Spell_" + variant.defName + "_";
            if (name.StartsWith(general, StringComparison.Ordinal))
            {
                string tail = name.Substring(general.Length);
                var direct = DefDatabase<SpellDef>.GetNamedSilentFail(tail);
                if (direct != null) return direct;
                return DefDatabase<SpellDef>.GetNamedSilentFail("MO_" + variant.parent + "_" + tail);
            }
            if (name.StartsWith(standard, StringComparison.Ordinal))
                return DefDatabase<SpellDef>.GetNamedSilentFail("MO_Spell_" + variant.parent + "_" + name.Substring(standard.Length));
            return null;
        }

        private static Texture2D Icon(SpellDef spell)
        {
            if (spell == null || string.IsNullOrEmpty(spell.affinity) || ConcordanceMod.Pack == null) return null;
            string affinity = spell.affinity;
            var variant = DefDatabase<AffinityVariantDef>.GetNamedSilentFail(affinity);
            string school = variant != null ? variant.parent : affinity;
            if (!ConcordanceAffinities.IsOurs(school)) return null;
            SpellDef parent = ParentSpell(spell);
            string name = parent?.defName ?? spell.defName;
            if (Icons.TryGetValue(name, out Texture2D cached)) return cached;
            if (Missing.Contains(name)) return null;
            string path = Path.Combine(AssetRoot, "UI", "Concordance", "SpellIcons", name + ".png");
            if (!File.Exists(path))
            {
                path = Path.Combine(AssetRoot, "Textures", "UI", "Concordance", "Medallions", school + ".png");
                if (!File.Exists(path))
                {
                    Missing.Add(name);
                    return null;
                }
            }
            try
            {
                var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (texture.LoadImage(File.ReadAllBytes(path)))
                {
                    texture.name = name;
                    texture.wrapMode = TextureWrapMode.Clamp;
                    texture.filterMode = FilterMode.Bilinear;
                    Icons[name] = texture;
                    return texture;
                }
                UnityEngine.Object.Destroy(texture);
            }
            catch (Exception e)
            {
                Log.Warning("[Concordance] Cannot load icon " + name + ": " + e.Message);
            }
            Missing.Add(name);
            return null;
        }

        private static bool IsTile(SpellDef spell, ref bool __result)
        {
            if (Icon(spell) == null) return true;
            __result = true;
            return false;
        }

        private static bool Coloured(SpellDef spell, ref Texture __result)
        {
            Texture2D icon = Icon(spell);
            if (icon == null) return true;
            __result = icon;
            return false;
        }

        private static void ApplyRussianSpellText()
        {
            if (LanguageDatabase.activeLanguage == null || ConcordanceMod.Pack == null) return;
            string language = LanguageDatabase.activeLanguage.folderName ?? "";
            if (!language.StartsWith("Russian", StringComparison.OrdinalIgnoreCase)) return;
            string folder = Path.Combine(AssetRoot, "Languages", "Russian", "DefInjected", "ManaOdyssey.SpellDef");
            if (!Directory.Exists(folder)) return;
            foreach (string file in Directory.GetFiles(folder, "*.xml"))
            {
                try
                {
                    var document = new XmlDocument { XmlResolver = null };
                    document.Load(file);
                    foreach (XmlNode entry in document.DocumentElement.ChildNodes)
                    {
                        string key = entry.Name;
                        int separator = key.LastIndexOf('.');
                        if (separator <= 0) continue;
                        string field = key.Substring(separator + 1);
                        if (field != "label" && field != "description") continue;
                        var spell = DefDatabase<SpellDef>.GetNamedSilentFail(key.Substring(0, separator));
                        if (spell == null) continue;
                        if (field == "label") spell.label = entry.InnerText;
                        else spell.description = entry.InnerText;
                    }
                }
                catch (Exception e)
                {
                    Log.Warning("[Concordance] Cannot read Russian spell text: " + e.Message);
                }
            }
            int localizedVariants = 0;
            foreach (SpellDef spell in DefDatabase<SpellDef>.AllDefsListForReading)
            {
                SpellDef parent = ParentSpell(spell);
                if (parent == null || parent == spell) continue;
                var variant = DefDatabase<AffinityVariantDef>.GetNamedSilentFail(spell.affinity);
                string key = "MO_Affinity_" + spell.affinity;
                string prefix = key.CanTranslate() ? key.Translate().ToString() : variant.label;
                spell.label = prefix + ": " + parent.label;
                spell.description = parent.description;
                localizedVariants++;
            }
            Log.Message("[Concordance] Russian spell text applied to " + localizedVariants + " variant spells.");
        }
    }
}
