using HarmonyLib;
using ManaOdyssey;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    [HarmonyPatch(typeof(SpellRun), "Fire")]
    public static class ConcordanceCastVisuals
    {
        public static void Postfix(SpellRun __instance, string id)
        {
            if (id != ManaCastUtility.CastMark || __instance.map == null || __instance.caster == null) return;
            var caster = __instance.caster;
            if (!caster.Spawned) return;
            var center = caster.DrawPos;
            var color = new Color(0.35f, 0.85f, 0.82f);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4f;
                var offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * 0.65f;
                FleckMaker.ThrowDustPuffThick(center + offset, __instance.map, 0.45f, color);
            }
        }
    }
}
