using System;
using System.Collections.Generic;
using ManaOdyssey;
using ManaOdyssey.Core;
using ManaOdyssey.Forge;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    // === Mechanic 06: Meta-modifier profile layered over real Spellforge recipes ===
    public enum SpellModifierProfile
    {
        Balanced = 0,
        Economical = 1,   // Refunds partial mana cost on cast
        SafeCast = 2,     // Reduces channel wear from casting
        Overcharged = 3,  // Accelerates spell evolution XP at slightly higher strain
        Harmonic = 4      // Feeds surge/reserve charge on Core Evolution
    }

    public class SpellModifierEntry : IExposable
    {
        public string recipeDefName = "";
        public SpellModifierProfile profile = SpellModifierProfile.Balanced;
        public int calibrationLevel = 0; // 0..3

        public void ExposeData()
        {
            Scribe_Values.Look(ref recipeDefName, "recipeDefName", "");
            Scribe_Values.Look(ref profile, "profile", SpellModifierProfile.Balanced);
            Scribe_Values.Look(ref calibrationLevel, "calibrationLevel", 0);
        }
    }

    // === Mechanic 08: Individual spell evolution ===
    public enum SpellEvolutionBranch
    {
        None = 0,
        Efficient = 1,
        Swift = 2,
        Empowered = 3,
        Harmonic = 4
    }

    public class SpellEvolutionEntry : IExposable
    {
        public int pawnId = -1;
        public string spellDefName = "";
        public int casts = 0;
        public SpellEvolutionBranch branch = SpellEvolutionBranch.None;

        public int Tier
        {
            get
            {
                if (casts >= 120) return 5;
                if (casts >= 80) return 4;
                if (casts >= 50) return 3;
                if (casts >= 25) return 2;
                if (casts >= 10) return 1;
                return 0;
            }
        }

        public void ExposeData()
        {
            Scribe_Values.Look(ref pawnId, "pawnId", -1);
            Scribe_Values.Look(ref spellDefName, "spellDefName", "");
            Scribe_Values.Look(ref casts, "casts", 0);
            Scribe_Values.Look(ref branch, "branch", SpellEvolutionBranch.None);
        }
    }

    // === Mechanic 09: Programmable rune rules on built MOC_ContourNode buildings ===
    public enum RuneTriggerKind
    {
        HostileNearby = 0,
        AllyLowMana = 1,
        StormWeather = 2,
        NightHours = 3,
        ChannelStrain = 4
    }

    public enum RuneConditionKind
    {
        Always = 0,
        TargetAwake = 1,
        TargetNotDowned = 2,
        ManaAbove25 = 3
    }

    public enum RuneActionKind
    {
        RestoreMana = 0,
        MendChannels = 1,
        GrantRuneWard = 2,
        ClearBlockage = 3
    }

    public class RuneProgram : IExposable
    {
        public int id;
        public bool enabled = true;
        public RuneTriggerKind trigger = RuneTriggerKind.AllyLowMana;
        public RuneConditionKind condition = RuneConditionKind.TargetNotDowned;
        public RuneActionKind action = RuneActionKind.RestoreMana;
        public int lastFiredTick = -99999;
        public int fireCount = 0;

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", 0);
            Scribe_Values.Look(ref enabled, "enabled", true);
            Scribe_Values.Look(ref trigger, "trigger", RuneTriggerKind.AllyLowMana);
            Scribe_Values.Look(ref condition, "condition", RuneConditionKind.TargetNotDowned);
            Scribe_Values.Look(ref action, "action", RuneActionKind.RestoreMana);
            Scribe_Values.Look(ref lastFiredTick, "lastFiredTick", -99999);
            Scribe_Values.Look(ref fireCount, "fireCount", 0);
        }
    }

    /// <summary>
    /// Real gameplay execution for V9.0 Stage 4 (Mechanics 06-10).
    /// Integrates directly with ManaOdyssey.Forge.GameComponent_Spellforge,
    /// ManaOdyssey.Reactions, ManaOdyssey.SpellRun.Cancel, and MOC_ContourNode.
    /// </summary>
    public static class ConcordanceV9MagicCraft
    {
        private const int RuneCooldownTicks = 750;
        private const float RuneRadius = 12f;

        // Runtime-only map element memory for Mechanic 07 reaction detection
        private static readonly Dictionary<int, Reactions.Nature> lastNatureByMap = new Dictionary<int, Reactions.Nature>();
        private static readonly Dictionary<int, int> lastNatureTickByMap = new Dictionary<int, int>();

        public static void ProcessRareTick(
            GameComponent_ConcordanceV9 gc,
            ConcordanceV9Settings cfg,
            List<Pawn> mages,
            int ticksElapsed)
        {
            if (!cfg.IsModuleActive(ConcordanceV9Module.RuneProgramming)) return;
            if (gc.runePrograms == null || gc.runePrograms.Count == 0) return;

            ThingDef nodeDef = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ContourNode");
            if (nodeDef == null) return;

            int now = Find.TickManager?.TicksGame ?? 0;
            var maps = Find.Maps;
            if (maps == null) return;

            for (int m = 0; m < maps.Count; m++)
            {
                Map map = maps[m];
                if (map == null) continue;
                var nodes = map.listerThings.ThingsOfDef(nodeDef);
                if (nodes == null || nodes.Count == 0) continue;

                for (int r = 0; r < gc.runePrograms.Count; r++)
                {
                    var prog = gc.runePrograms[r];
                    if (prog == null || !prog.enabled) continue;
                    if (now - prog.lastFiredTick < RuneCooldownTicks) continue;

                    // Pick first node & eligible colony mage on this map within RuneRadius
                    for (int n = 0; n < nodes.Count; n++)
                    {
                        Thing node = nodes[n];
                        if (node == null || !node.Spawned) continue;
                        if (!TriggerMatches(map, node.Position, prog.trigger, mages, out Pawn target)) continue;
                        if (target == null || !ConditionMatches(target, prog.condition)) continue;

                        if (ExecuteRuneAction(gc, target, prog.action))
                        {
                            prog.lastFiredTick = now;
                            prog.fireCount++;
                            break;
                        }
                    }
                }
            }
        }

        private static bool TriggerMatches(Map map, IntVec3 pos, RuneTriggerKind trigger, List<Pawn> mages, out Pawn target)
        {
            target = null;
            bool hostileNear = false;
            if (trigger == RuneTriggerKind.HostileNearby)
            {
                var all = map.mapPawns.AllPawnsSpawned;
                for (int i = 0; i < all.Count; i++)
                {
                    Pawn f = all[i];
                    if (f != null && !f.Dead && f.HostileTo(Faction.OfPlayer) && f.Position.InHorDistOf(pos, RuneRadius + 4f))
                    {
                        hostileNear = true;
                        break;
                    }
                }
                if (!hostileNear) return false;
            }
            else if (trigger == RuneTriggerKind.StormWeather)
            {
                if (map.weatherManager == null || map.weatherManager.RainRate < 0.2f) return false;
            }
            else if (trigger == RuneTriggerKind.NightHours)
            {
                int hour = GenLocalDate.HourOfDay(map);
                if (hour >= 6 && hour < 21) return false;
            }

            var gc = GameComponent_ConcordanceV9.Self;
            for (int i = 0; i < mages.Count; i++)
            {
                Pawn p = mages[i];
                if (p == null || p.Dead || !p.Spawned || p.Map != map) continue;
                if (!p.Position.InHorDistOf(pos, RuneRadius)) continue;

                var cast = p.TryGetComp<CompManaCast>();
                if (trigger == RuneTriggerKind.AllyLowMana)
                {
                    if (cast != null && cast.Mana < cast.MaxMana * 0.55f) { target = p; return true; }
                    continue;
                }
                if (trigger == RuneTriggerKind.ChannelStrain)
                {
                    var anat = gc?.GetOrCreateAnatomy(p);
                    if (anat != null && anat.GetIntegrity(CorePartKind.Channels) < 75f) { target = p; return true; }
                    continue;
                }
                target = p;
                return true;
            }
            return false;
        }

        private static bool ConditionMatches(Pawn p, RuneConditionKind cond)
        {
            switch (cond)
            {
                case RuneConditionKind.TargetAwake: return p.Awake();
                case RuneConditionKind.TargetNotDowned: return !p.Downed;
                case RuneConditionKind.ManaAbove25:
                    var c = p.TryGetComp<CompManaCast>();
                    return c != null && c.Mana >= c.MaxMana * 0.25f;
                default: return true;
            }
        }

        private static bool ExecuteRuneAction(GameComponent_ConcordanceV9 gc, Pawn target, RuneActionKind action)
        {
            switch (action)
            {
                case RuneActionKind.RestoreMana:
                    var cast = target.TryGetComp<CompManaCast>();
                    if (cast == null || cast.Mana >= cast.MaxMana * 0.99f) return false;
                    cast.SetMana(Mathf.Min(cast.MaxMana, cast.Mana + 18f));
                    return true;

                case RuneActionKind.MendChannels:
                    var anat = gc?.GetOrCreateAnatomy(target);
                    if (anat == null || anat.GetIntegrity(CorePartKind.Channels) >= 99f) return false;
                    anat.SetIntegrity(CorePartKind.Channels, anat.GetIntegrity(CorePartKind.Channels) + 12f);
                    return true;

                case RuneActionKind.GrantRuneWard:
                    HediffDef wd = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_RuneWard");
                    if (wd == null || target.health?.hediffSet == null) return false;
                    if (target.health.hediffSet.HasHediff(wd)) return false;
                    target.health.AddHediff(wd);
                    return true;

                case RuneActionKind.ClearBlockage:
                    HediffDef bl = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ChannelBlockage");
                    if (bl == null || target.health?.hediffSet == null) return false;
                    Hediff h = target.health.hediffSet.GetFirstHediffOfDef(bl);
                    if (h == null) return false;
                    target.health.RemoveHediff(h);
                    return true;
            }
            return false;
        }

        /// <summary>Called from ConcordanceV9CoreMechanics.OnSpellCast (Mechanics 06, 07, 08).</summary>
        public static void OnSpellCast(Pawn caster, SpellDef spell)
        {
            if (caster == null || spell == null || !caster.IsColonist) return;
            var gc = GameComponent_ConcordanceV9.Self;
            var cfg = GameComponent_ConcordanceV9.V9Settings;
            if (gc == null || cfg == null) return;

            var cast = caster.TryGetComp<CompManaCast>();
            float cost = ManaCastUtility.ManaCostOf(caster, spell);

            // Mechanic 06: Apply Concordance Spellforge modifier profile
            if (cfg.IsModuleActive(ConcordanceV9Module.SpellBuilder))
            {
                var mod = FindModifier(gc, spell.defName);
                if (mod != null && cast != null)
                {
                    float bonus = 1f + mod.calibrationLevel * 0.25f;
                    switch (mod.profile)
                    {
                        case SpellModifierProfile.Economical:
                            cast.SetMana(Mathf.Min(cast.MaxMana, cast.Mana + cost * 0.14f * bonus));
                            break;
                        case SpellModifierProfile.SafeCast:
                            var anat = gc.GetOrCreateAnatomy(caster);
                            anat.SetIntegrity(CorePartKind.Channels, anat.GetIntegrity(CorePartKind.Channels) + 0.40f * bonus);
                            break;
                        case SpellModifierProfile.Harmonic:
                            var evo = gc.GetOrCreateEvolution(caster);
                            evo.surgeCharge = Mathf.Min(100f, evo.surgeCharge + 4f * bonus);
                            break;
                    }
                }
            }

            // Mechanic 07: Live elemental reaction tracking using real ManaOdyssey.Reactions
            if (cfg.IsModuleActive(ConcordanceV9Module.ElementalReactions) && caster.Map != null)
            {
                Reactions.Nature curNat = Reactions.NatureOf(spell.affinity);
                int mapId = caster.Map.uniqueID;
                int now = Find.TickManager?.TicksGame ?? 0;
                if (curNat != Reactions.Nature.None)
                {
                    if (lastNatureByMap.TryGetValue(mapId, out Reactions.Nature prevNat) &&
                        lastNatureTickByMap.TryGetValue(mapId, out int prevTick) &&
                        now - prevTick <= 1800)
                    {
                        Reactions.Kind kind = Reactions.Between(prevNat, curNat);
                        if (kind != Reactions.Kind.None)
                        {
                            string rxKey = $"{prevNat}+{curNat}:{kind}";
                            if (gc.discoveredReactions.Add(rxKey))
                            {
                                AwakeningAndControlUtil.GrantBonusSpellPoints(caster, 1);
                                Messages.Message("MOC_V9_Msg_ReactionDiscovered".Translate(kind.ToString(), prevNat.ToString(), curNat.ToString()),
                                    caster, MessageTypeDefOf.PositiveEvent, false);
                            }
                        }
                    }
                    lastNatureByMap[mapId] = curNat;
                    lastNatureTickByMap[mapId] = now;
                }
            }

            // Mechanic 08: Individual spell evolution & branch bonus
            if (cfg.IsModuleActive(ConcordanceV9Module.SpellEvolution))
            {
                var entry = GetOrCreateEvolution(gc, caster.thingIDNumber, spell.defName);
                int step = 1;
                if (cfg.IsModuleActive(ConcordanceV9Module.SpellBuilder))
                {
                    var mod = FindModifier(gc, spell.defName);
                    if (mod != null && mod.profile == SpellModifierProfile.Overcharged) step = 2;
                }
                int oldTier = entry.Tier;
                entry.casts += step;
                if (entry.Tier > oldTier)
                {
                    Messages.Message("MOC_V9_Msg_SpellEvolved".Translate(caster.LabelShortCap, spell.label ?? spell.defName, entry.Tier),
                        caster, MessageTypeDefOf.PositiveEvent, false);
                }
                if (cast != null && entry.Tier >= 1)
                {
                    switch (entry.branch)
                    {
                        case SpellEvolutionBranch.Efficient:
                            cast.SetMana(Mathf.Min(cast.MaxMana, cast.Mana + cost * (0.04f * entry.Tier)));
                            break;
                        case SpellEvolutionBranch.Swift:
                            var anat = gc.GetOrCreateAnatomy(caster);
                            anat.SetIntegrity(CorePartKind.Channels, anat.GetIntegrity(CorePartKind.Channels) + 0.25f * entry.Tier);
                            break;
                        case SpellEvolutionBranch.Harmonic:
                            var evo = gc.GetOrCreateEvolution(caster);
                            evo.surgeCharge = Mathf.Min(100f, evo.surgeCharge + 2f * entry.Tier);
                            break;
                    }
                }
            }
        }

        /// <summary>Mechanic 10: Harmony postfix on verified ManaOdyssey.SpellRun.Cancel().</summary>
        public static void OnSpellCancelled(SpellRun run)
        {
            if (run == null || run.released) return;
            Pawn caster = run.caster;
            if (caster == null || !caster.IsColonist || caster.Dead) return;

            var gc = GameComponent_ConcordanceV9.Self;
            var cfg = GameComponent_ConcordanceV9.V9Settings;
            if (gc == null || cfg == null || !cfg.IsModuleActive(ConcordanceV9Module.InterruptedCasting)) return;

            int id = caster.thingIDNumber;
            gc.interruptCountByPawn[id] = (gc.interruptCountByPawn.TryGetValue(id, out int prev) ? prev : 0) + 1;

            float strain = Mathf.Clamp(cfg.channelStrainMultiplier, 0f, 2.5f);
            if (strain <= 0.05f) return;

            var cast = caster.TryGetComp<CompManaCast>();
            if (cast != null) cast.SetMana(Mathf.Max(0f, cast.Mana - 8f * strain));

            HediffDef daze = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_InterruptDaze");
            if (daze != null && caster.health?.hediffSet != null && !caster.health.hediffSet.HasHediff(daze))
            {
                caster.health.AddHediff(daze);
            }
            Messages.Message("MOC_V9_Msg_CastInterrupted".Translate(caster.LabelShortCap),
                caster, MessageTypeDefOf.NegativeEvent, false);
        }

        // === Helpers & Public UI Actions ===
        public static List<SpellRecipe> GetSpellforgeRecipes(Pawn p)
        {
            var sf = GameComponent_Spellforge.Get;
            if (sf == null || p == null) return new List<SpellRecipe>();
            return sf.BookOf(p) ?? new List<SpellRecipe>();
        }

        public static SpellModifierEntry FindModifier(GameComponent_ConcordanceV9 gc, string defName)
        {
            if (gc?.spellModifiers == null || string.IsNullOrEmpty(defName)) return null;
            for (int i = 0; i < gc.spellModifiers.Count; i++)
                if (gc.spellModifiers[i].recipeDefName == defName) return gc.spellModifiers[i];
            return null;
        }

        public static SpellModifierEntry GetOrCreateModifier(GameComponent_ConcordanceV9 gc, string defName)
        {
            var found = FindModifier(gc, defName);
            if (found != null) return found;
            found = new SpellModifierEntry { recipeDefName = defName };
            gc.spellModifiers.Add(found);
            return found;
        }

        public static bool TryCalibrateModifier(Pawn p, string defName)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null || p?.Map == null) return false;
            var mod = GetOrCreateModifier(gc, defName);
            if (mod.calibrationLevel >= 3) return false;
            if (p.Map.resourceCounter.GetCount(ThingDefOf.Silver) < 50)
            {
                Messages.Message("MOC_V9_Msg_NotEnoughSilver".Translate(50), p, MessageTypeDefOf.RejectInput, false);
                return false;
            }
            int remaining = 50;
            var list = p.Map.listerThings.ThingsOfDef(ThingDefOf.Silver);
            for (int i = list.Count - 1; i >= 0 && remaining > 0; i--)
            {
                Thing t = list[i];
                if (t == null || t.Destroyed) continue;
                int take = Math.Min(remaining, t.stackCount);
                t.SplitOff(take).Destroy();
                remaining -= take;
            }
            mod.calibrationLevel++;
            Messages.Message("MOC_V9_Msg_Calibrated".Translate(defName, mod.calibrationLevel),
                p, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static SpellEvolutionEntry GetOrCreateEvolution(GameComponent_ConcordanceV9 gc, int pawnId, string defName)
        {
            for (int i = 0; i < gc.spellEvolutions.Count; i++)
            {
                var e = gc.spellEvolutions[i];
                if (e != null && e.pawnId == pawnId && e.spellDefName == defName) return e;
            }
            var created = new SpellEvolutionEntry { pawnId = pawnId, spellDefName = defName };
            gc.spellEvolutions.Add(created);
            return created;
        }

        public static List<SpellEvolutionEntry> GetPawnEvolutions(GameComponent_ConcordanceV9 gc, int pawnId)
        {
            var res = new List<SpellEvolutionEntry>();
            if (gc?.spellEvolutions == null) return res;
            for (int i = 0; i < gc.spellEvolutions.Count; i++)
                if (gc.spellEvolutions[i]?.pawnId == pawnId) res.Add(gc.spellEvolutions[i]);
            return res;
        }

        public static RuneProgram AddRuneProgram(GameComponent_ConcordanceV9 gc)
        {
            int nextId = 1;
            for (int i = 0; i < gc.runePrograms.Count; i++)
                if (gc.runePrograms[i].id >= nextId) nextId = gc.runePrograms[i].id + 1;
            var p = new RuneProgram { id = nextId };
            gc.runePrograms.Add(p);
            return p;
        }

        public static int GetInterruptCount(GameComponent_ConcordanceV9 gc, Pawn p)
        {
            if (gc?.interruptCountByPawn == null || p == null) return 0;
            return gc.interruptCountByPawn.TryGetValue(p.thingIDNumber, out int v) ? v : 0;
        }
    }
}
