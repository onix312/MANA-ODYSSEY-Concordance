using System.Collections.Generic;
using ManaOdyssey.Core;
using UnityEngine;

namespace ManaOdysseyConcordance
{
    /// <summary>
    /// Central registry of the 10 magic schools (affinities) added by MANA ODYSSEY: Concordance.
    /// Avoids overlap with the 17 base affinities as well as Love and Sound.
    /// </summary>
    public static class ConcordanceAffinities
    {
        public sealed class Spec
        {
            public readonly string Key;
            public readonly Affinities.Kind Kind;
            public readonly string HexColor;
            public readonly float Weight;
            public readonly string BaseCircleVfx; // fallback cast ring reference if ever needed

            public Color Color
            {
                get
                {
                    ColorUtility.TryParseHtmlString(HexColor, out Color c);
                    return c;
                }
            }

            public Spec(string key, Affinities.Kind kind, string hexColor, float weight, string baseCircleVfx)
            {
                Key = key;
                Kind = kind;
                HexColor = hexColor;
                Weight = weight;
                BaseCircleVfx = baseCircleVfx;
            }
        }

        public static readonly Spec[] All =
        {
            // Primary (3 stars, weight ~8-10)
            new Spec("Restraint", Affinities.Kind.Primary,    "#5EC2B7", 9.0f,  "MO_Water_Cast_Saint"),
            new Spec("Bastion",   Affinities.Kind.Primary,    "#D9B25F", 8.5f,  "MO_Earth_Cast_Saint"),

            // Secondary (4 stars, weight ~2.8-3.0)
            new Spec("Alchemy",   Affinities.Kind.Secondary,  "#74D14C", 3.0f,  "MO_Wood_Cast_Saint"),
            new Spec("Gravity",   Affinities.Kind.Secondary,  "#7B68EE", 2.8f,  "MO_Star_Cast_Saint"),
            new Spec("Mirage",    Affinities.Kind.Secondary,  "#E392D8", 2.8f,  "MO_Cloud_Cast_Saint"),
            new Spec("Runes",     Affinities.Kind.Secondary,  "#F2B84B", 3.0f,  "MO_Light_Cast_Saint"),
            new Spec("Tether",    Affinities.Kind.Secondary,  "#4DB8FF", 2.8f,  "MO_Mana_Cast_Saint"),

            // Primordial (5 stars, weight ~0.22-0.30)
            new Spec("Dream",      Affinities.Kind.Primordial, "#9B72FF", 0.28f, "MO_Dark_Cast_Saint"),
            new Spec("Oath",       Affinities.Kind.Primordial, "#F5F0C4", 0.26f, "MO_Light_Cast_Saint"),
            new Spec("Rift",       Affinities.Kind.Primordial, "#D93870", 0.22f, "MO_Time_Cast_Saint"),

            // V3 Expansion Schools (+6 -> 16 total!)
            new Spec("Magnetism",  Affinities.Kind.Primary,    "#5D8BE0", 8.2f,  "MO_Metal_Cast_Saint"),
            new Spec("Weather",    Affinities.Kind.Secondary,  "#6FBED9", 3.1f,  "MO_Wind_Cast_Saint"),
            new Spec("Chronicle",  Affinities.Kind.Secondary,  "#D8A86C", 2.9f,  "MO_Time_Cast_Saint"),
            new Spec("Beastcraft", Affinities.Kind.Secondary,  "#82B85E", 3.1f,  "MO_Wood_Cast_Saint"),
            new Spec("Astral",     Affinities.Kind.Primordial, "#7EA6FF", 0.27f, "MO_Star_Cast_Saint"),
            new Spec("Sanctum",    Affinities.Kind.Primordial, "#E8C98E", 0.25f, "MO_Light_Cast_Saint"),

            // V7 Expansion Schools (+2 -> 18 total!)
            new Spec("Steam",      Affinities.Kind.Secondary,  "#A8C0C8", 3.0f,  "MO_Cloud_Cast_Saint"),
            new Spec("Ink",        Affinities.Kind.Secondary,  "#3E4A6B", 2.9f,  "MO_Dark_Cast_Saint"),
        };

        private static readonly Dictionary<string, Spec> byKey = BuildMap();

        private static Dictionary<string, Spec> BuildMap()
        {
            var dict = new Dictionary<string, Spec>();
            for (int i = 0; i < All.Length; i++)
                dict[All[i].Key] = All[i];
            return dict;
        }

        public static bool IsOurs(string key) => !string.IsNullOrEmpty(key) && byKey.ContainsKey(key);

        public static Spec Get(string key) => key != null && byKey.TryGetValue(key, out Spec s) ? s : null;
    }
}
