using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;
using RimWorld;

namespace ManaOdysseyConcordance
{
    // The glyphs are drawn from geometry at runtime. Their colours and
    // motion are independent of the effects provided by the base mod.
    public static class ConcordanceGlyphs
    {
        private static readonly Dictionary<string, Color> Colours = new Dictionary<string, Color>
        {
            { "Restraint", new Color(.30f,.84f,.56f) }, { "Bastion", new Color(.94f,.62f,.22f) },
            { "Alchemy", new Color(.69f,.86f,.24f) }, { "Astral", new Color(.39f,.55f,1f) },
            { "Beastcraft", new Color(.39f,.77f,.31f) }, { "Chronicle", new Color(.92f,.65f,.35f) },
            { "Dream", new Color(.71f,.43f,.98f) }, { "Gravity", new Color(.31f,.62f,.95f) },
            { "Ink", new Color(.29f,.83f,.83f) }, { "Magnetism", new Color(.38f,.65f,.87f) },
            { "Mirage", new Color(.96f,.40f,.69f) }, { "Oath", new Color(.98f,.54f,.28f) },
            { "Rift", new Color(.62f,.40f,.97f) }, { "Runes", new Color(.91f,.56f,.27f) },
            { "Sanctum", new Color(1f,.79f,.40f) }, { "Steam", new Color(.38f,.87f,.82f) },
            { "Tether", new Color(.91f,.45f,.73f) }, { "Weather", new Color(.39f,.75f,.99f) }
        };

        public static void Draw(Map map, IntVec3 cell, string school, string mode, int phase)
        {
            if (map == null || !cell.InBounds(map)) return;
            if (!Colours.TryGetValue(school ?? "", out Color colour)) colour = Color.white;
            int hash = 17;
            foreach (char c in mode ?? "") hash = unchecked(hash * 31 + c);
            int pattern = (hash & int.MaxValue) % 9;
            int arms = 4 + ((hash & int.MaxValue) / 9) % 5;
            float radius = .75f + phase * .64f;
            Vector3 origin = cell.ToVector3Shifted();
            for (int i = 0; i < 32; i++)
            {
                float t = i / 32f;
                float angle = t * Mathf.PI * 2f + phase * .17f;
                float r = radius * (i % 2 == 0 ? 1f : .57f);
                switch (pattern)
                {
                    case 0: r *= .82f + .18f * Mathf.Cos(t * Mathf.PI * 2f * arms); break;
                    case 1: angle += t * 1.4f; r *= .42f + .58f * t; break;
                    case 2: r *= i % 4 == 0 ? .65f : 1f; break;
                    case 3: angle = (i / 4) * Mathf.PI / 4f + phase * .12f; r *= .53f + (i % 4) * .14f; break;
                    case 4: r *= .78f + .22f * Mathf.Sin(t * Mathf.PI * 2f * (arms + 1)); break;
                    case 5: angle = (i % 16) * Mathf.PI * 2f / 16f + phase * (i < 16 ? .15f : -.15f); break;
                    case 6: r *= .68f + .32f * Mathf.Abs(Mathf.Sin(angle * arms)); break;
                    case 7: angle += .28f * Mathf.Sin(t * Mathf.PI * 2f * arms); break;
                    case 8: r *= .56f + .44f * Mathf.Abs(Mathf.Cos(angle * 3f)); break;
                }
                Vector3 pos = origin + new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
                Color tint = i % 8 == 0 ? Color.Lerp(colour, Color.white, .55f) : colour;
                FleckMaker.ThrowDustPuffThick(pos, map, .22f + (3 - phase) * .035f, tint);
            }
            for (int i = 0; i < arms; i++)
            {
                float angle = i * Mathf.PI * 2f / arms - phase * .21f;
                Vector3 inner = origin + new Vector3(Mathf.Cos(angle) * radius * .3f, 0f,
                    Mathf.Sin(angle) * radius * .3f);
                FleckMaker.ThrowDustPuffThick(inner, map, .31f, Color.Lerp(colour, Color.white, .6f));
            }
        }
    }
}
