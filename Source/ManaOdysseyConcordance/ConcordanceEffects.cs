using System;
using System.Collections.Generic;
using System.Linq;
using ManaOdyssey;
using ManaOdyssey.Core;
using ManaOdyssey.Council;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    internal static class EffectUtil
    {
        public static Thing HitThing(SpellRun run, SpellMoment moment)
        {
            return moment.flight ? moment.thing : (moment.thing ?? run.targetThing);
        }
    }

    // =========================================================================
    // 1. Restraint (Non-lethal control & capture)
    // =========================================================================

    /// <summary>Gentle painless sedation over an area or single pawn — zero lethal damage!</summary>
    public class SpellEffect_NonLethalSedate : SpellEffect
    {
        public float radius = 0f;
        public float severity = 0.45f;
        public float stunSeconds = 1.5f;
        public bool enemiesOnly = true;
        public bool disarm = false;
        public bool markCapture = false;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            float power = run.Power(severity) * ConcordanceMod.Settings.nonLethalSedatePower;

            if (radius <= 0.01f)
            {
                Pawn target = EffectUtil.HitThing(run, moment) as Pawn;
                if (target != null) SedateOne(run, target, power);
                return;
            }

            float r = run.Size(radius);
            Vector3 center = PosOf(run, moment);
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == null || p.Dead || p == run.caster) continue;
                if (enemiesOnly && run.caster != null && !p.HostileTo(run.caster)) continue;
                if ((p.Position.ToVector3Shifted() - center).MagnitudeHorizontal() > r) continue;
                SedateOne(run, p, power);
            }
            FleckMaker.ThrowDustPuffThick(center, map, Mathf.Clamp(r, 1f, 5f), new Color(0.37f, 0.76f, 0.72f));
        }

        private void SedateOne(SpellRun run, Pawn p, float power)
        {
            AwakeningAndControlUtil.ApplySedation(p, Mathf.Clamp(power, 0.08f, 0.98f));
            if (stunSeconds > 0f && p.stances?.stunner != null)
            {
                p.stances.stunner.StunFor(Mathf.RoundToInt(run.Time(stunSeconds) * 60f), run.caster, false, true);
            }
            if (disarm && p.equipment?.Primary != null && p.Map != null)
            {
                p.equipment.TryDropEquipment(p.equipment.Primary, out _, p.Position, false);
            }
            if (markCapture)
            {
                AwakeningAndControlUtil.MarkForCapture(p);
            }
        }

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            if (radius > 0.01f) ManaCastUtility.DrawArea(ctx, CellOf(aim), ctx.Size(radius));
        }
    }

    /// <summary>Marks an enemy for safe non-lethal capture, gently disarming when weakened.</summary>
    public class SpellEffect_CaptureMark : SpellEffect
    {
        public float radius = 0f;
        public float shackleSeconds = 30f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            if (radius <= 0.01f)
            {
                Pawn target = EffectUtil.HitThing(run, moment) as Pawn;
                if (target != null) ApplyOne(run, target);
                return;
            }
            float r = run.Size(radius);
            Vector3 center = PosOf(run, moment);
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == null || p.Dead || p == run.caster || (run.caster != null && !p.HostileTo(run.caster))) continue;
                if ((p.Position.ToVector3Shifted() - center).MagnitudeHorizontal() > r) continue;
                ApplyOne(run, p);
            }
        }

        private void ApplyOne(SpellRun run, Pawn p)
        {
            AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_Shackled, run.Time(shackleSeconds), 1f);
            AwakeningAndControlUtil.MarkForCapture(p);
            FleckMaker.ThrowLightningGlow(p.Position.ToVector3Shifted(), p.Map, 1.0f);
        }

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            if (radius > 0.01f) ManaCastUtility.DrawArea(ctx, CellOf(aim), ctx.Size(radius));
        }
    }

    /// <summary>Teleports a downed/shackled enemy directly to a prison bed (or ally to a medical bed!).</summary>
    public class SpellEffect_EvacuateCaptive : SpellEffect
    {
        public bool prisonForHostiles = true;
        public float radius = 3.5f;
        public int maxCount = 3;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            Vector3 center = PosOf(run, moment);
            float r = run.Size(radius);
            int moved = 0;

            var candidates = map.mapPawns.AllPawnsSpawned
                .Where(p => !p.Dead && p != run.caster && (p.Position.ToVector3Shifted() - center).MagnitudeHorizontal() <= r)
                .Where(p => p.Downed || p.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_Shackled) == true)
                .OrderBy(p => (p.Position.ToVector3Shifted() - center).MagnitudeHorizontal())
                .ToList();

            foreach (Pawn p in candidates)
            {
                if (moved >= maxCount) break;
                bool hostile = run.caster != null && p.HostileTo(run.caster);
                if (hostile && prisonForHostiles)
                {
                    if (AwakeningAndControlUtil.TeleportToBestBed(p, true)) moved++;
                }
                else if (!hostile)
                {
                    if (AwakeningAndControlUtil.TeleportToBestBed(p, false)) moved++;
                }
            }

            if (moved > 0 && run.caster?.Faction == Faction.OfPlayer)
            {
                Messages.Message("MOC_Msg_Evacuated".Translate(moved.Named("N")), run.caster, MessageTypeDefOf.PositiveEvent);
            }
        }

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            ManaCastUtility.DrawArea(ctx, CellOf(aim), ctx.Size(radius));
        }
    }

    /// <summary>Stops mental breaks, social fights, berserk rages & forces enemies into passive sedation/retreat.</summary>
    public class SpellEffect_MassPacify : SpellEffect
    {
        public float radius = 8f;
        public bool sedateHostiles = true;
        public float hostileSedate = 0.65f;
        public bool restoreMood = true;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            float r = run.Size(radius);
            Vector3 center = PosOf(run, moment);

            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == null || p.Dead) continue;
                if ((p.Position.ToVector3Shifted() - center).MagnitudeHorizontal() > r) continue;

                if (p.InMentalState) p.mindState?.mentalStateHandler?.CurState?.RecoverFromState();
                if (run.caster != null && p.HostileTo(run.caster))
                {
                    if (sedateHostiles) AwakeningAndControlUtil.ApplySedation(p, hostileSedate * ConcordanceMod.Settings.nonLethalSedatePower);
                    if (p.stances?.stunner != null) p.stances.stunner.StunFor(180, run.caster, false, true);
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_TruceSilence, run.Time(20f), 1f);
                }
                else
                {
                    if (restoreMood && p.needs?.mood?.thoughts?.memories != null && ConcordanceDefOf.MOC_Thought_Serenity != null)
                        p.needs.mood.thoughts.memories.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_SerenityAura, run.Time(45f), 1f);
                }
            }
            FleckMaker.ThrowLightningGlow(center, map, Mathf.Clamp(r * 0.45f, 1.5f, 4.5f));
        }

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            ManaCastUtility.DrawArea(ctx, CellOf(aim), ctx.Size(radius));
        }
    }

    // =========================================================================
    // 2. Gravity (Spatial pulling/pushing)
    // =========================================================================

    public class SpellEffect_GravityPull : SpellEffect
    {
        public float radius = 7.5f;
        public float strength = 4.5f; // positive = pull inward, negative = push outward
        public float stunSeconds = 1.2f;
        public bool enemiesOnly = true;
        public bool applyZeroG = false;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            float r = run.Size(radius);
            Vector3 center = PosOf(run, moment);
            IntVec3 centerCell = center.ToIntVec3();

            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == null || p.Dead || p == run.caster) continue;
                if (enemiesOnly && run.caster != null && !p.HostileTo(run.caster)) continue;
                float dist = p.Position.DistanceTo(centerCell);
                if (dist > r || dist < 0.8f) continue;

                Vector3 dir = (center - p.Position.ToVector3Shifted()).normalized;
                if (strength < 0f) dir = -dir;
                float move = Mathf.Min(Mathf.Abs(run.Size(strength)), dist - 0.5f);
                if (strength < 0f) move = Mathf.Abs(run.Size(strength));
                IntVec3 targetCell = (p.Position.ToVector3Shifted() + dir * move).ToIntVec3();

                if (targetCell.InBounds(map) && targetCell.Walkable(map))
                {
                    p.Position = targetCell;
                    p.Notify_Teleported(false, false);
                }
                if (stunSeconds > 0f && p.stances?.stunner != null)
                {
                    p.stances.stunner.StunFor(Mathf.RoundToInt(run.Time(stunSeconds) * 60f), run.caster, false, true);
                }
                if (applyZeroG)
                {
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_ZeroG, run.Time(12f), 1f);
                }
            }
            FleckMaker.ThrowDustPuffThick(center, map, Mathf.Clamp(r * 0.5f, 1.5f, 4f), new Color(0.48f, 0.41f, 0.93f));
        }

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            ManaCastUtility.DrawArea(ctx, CellOf(aim), ctx.Size(radius));
        }
    }

    // =========================================================================
    // 3. Mirage & Rift (Swap, Decoy, Banish, Pocket Gather)
    // =========================================================================

    public class SpellEffect_SwapPositions : SpellEffect
    {
        public bool dizzyTarget = true;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn caster = run.caster;
            Pawn target = EffectUtil.HitThing(run, moment) as Pawn;
            if (caster == null || target == null || caster.Map == null || target.Map != caster.Map || caster == target) return;

            IntVec3 cPos = caster.Position;
            IntVec3 tPos = target.Position;
            if (!cPos.Walkable(caster.Map) || !tPos.Walkable(caster.Map)) return;

            caster.Position = tPos;
            target.Position = cPos;
            caster.Notify_Teleported(true, false);
            target.Notify_Teleported(true, false);

            if (dizzyTarget && target.HostileTo(caster))
            {
                AwakeningAndControlUtil.AddTimedHediff(target, ConcordanceDefOf.MOC_Dazzled, run.Time(8f), 1f);
                target.stances?.stunner?.StunFor(90, caster, false, true);
            }
            FleckMaker.ThrowLightningGlow(cPos.ToVector3Shifted(), caster.Map, 1.2f);
            FleckMaker.ThrowLightningGlow(tPos.ToVector3Shifted(), caster.Map, 1.2f);
        }
    }

    public class SpellEffect_SpawnDecoy : SpellEffect
    {
        public ThingDef decoyDef;
        public float durationSeconds = 15f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            ThingDef def = decoyDef ?? ConcordanceDefOf.MOC_DecoyBeacon;
            if (map == null || def == null) return;
            IntVec3 c = PosOf(run, moment).ToIntVec3();
            if (!c.InBounds(map)) return;
            if (!ManaCastUtility.FreeSpot(map, c, 3f, out IntVec3 spot)) spot = c;
            Thing decoy = ThingMaker.MakeThing(def);
            if (run.caster?.Faction != null) decoy.SetFactionDirect(run.caster.Faction);
            GenSpawn.Spawn(decoy, spot, map);
            CompConcordanceDecoy comp = decoy.TryGetComp<CompConcordanceDecoy>();
            if (comp != null) comp.SetLifetime(Mathf.RoundToInt(run.Time(durationSeconds) * 60f));
            FleckMaker.ThrowLightningGlow(spot.ToVector3Shifted(), map, 1.5f);
        }
    }

    public class SpellEffect_BanishPhase : SpellEffect
    {
        public float radius = 0f;
        public float durationSeconds = 18f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            float secs = run.Time(durationSeconds);
            if (radius <= 0.01f)
            {
                Pawn target = EffectUtil.HitThing(run, moment) as Pawn;
                if (target != null) PhaseOne(run, target, secs);
                return;
            }
            float r = run.Size(radius);
            Vector3 center = PosOf(run, moment);
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == null || p.Dead || p == run.caster || (run.caster != null && !p.HostileTo(run.caster))) continue;
                if ((p.Position.ToVector3Shifted() - center).MagnitudeHorizontal() > r) continue;
                PhaseOne(run, p, secs);
            }
        }

        private void PhaseOne(SpellRun run, Pawn p, float secs)
        {
            AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_PhaseBanished, secs, 1f);
            p.stances?.stunner?.StunFor(Mathf.RoundToInt(Mathf.Min(secs, 8f) * 60f), run.caster, false, true);
            FleckMaker.ThrowLightningGlow(p.Position.ToVector3Shifted(), p.Map, 1.5f);
        }

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            if (radius > 0.01f) ManaCastUtility.DrawArea(ctx, CellOf(aim), ctx.Size(radius));
        }
    }

    public class SpellEffect_PocketGather : SpellEffect
    {
        public float radius = 8f;
        public bool gatherItems = true;
        public bool gatherDownedAllies = true;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn caster = run.caster;
            Map map = run.map;
            if (caster == null || map == null) return;
            float r = run.Size(radius);
            Vector3 center = PosOf(run, moment);

            if (gatherItems)
            {
                var items = map.listerThings.ThingsInGroup(ThingRequestGroup.HaulableEver)
                    .Where(t => t.Spawned && (t.Position.ToVector3Shifted() - center).MagnitudeHorizontal() <= r)
                    .Take(12)
                    .ToList();
                foreach (Thing item in items)
                {
                    if (ManaCastUtility.FreeSpot(map, caster.Position, 3f, out IntVec3 dest))
                    {
                        item.DeSpawn(DestroyMode.Vanish);
                        GenSpawn.Spawn(item, dest, map);
                    }
                }
            }
            if (gatherDownedAllies)
            {
                var allies = map.mapPawns.AllPawnsSpawned
                    .Where(p => p != caster && !p.Dead && p.Downed && !p.HostileTo(caster) && (p.Position.ToVector3Shifted() - center).MagnitudeHorizontal() <= r)
                    .Take(4)
                    .ToList();
                foreach (Pawn a in allies)
                {
                    if (ManaCastUtility.FreeSpot(map, caster.Position, 2.5f, out IntVec3 dest))
                    {
                        a.Position = dest;
                        a.Notify_Teleported(true, false);
                    }
                }
            }
            FleckMaker.ThrowLightningGlow(caster.Position.ToVector3Shifted(), map, 1.4f);
        }

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            ManaCastUtility.DrawArea(ctx, CellOf(aim), ctx.Size(radius));
        }
    }

    // =========================================================================
    // 4. Runes (Persistent proximity glyphs & chain detonation)
    // =========================================================================

    public class SpellEffect_InscribeRune : SpellEffect
    {
        public ThingDef runeDef;
        public float durationSeconds = 300f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null || runeDef == null) return;
            IntVec3 cell = PosOf(run, moment).ToIntVec3();
            if (!cell.InBounds(map)) return;
            if (!cell.Standable(map) && !ManaCastUtility.FreeSpot(map, cell, 2.5f, out cell)) return;

            Thing rune = ThingMaker.MakeThing(runeDef);
            if (run.caster?.Faction != null) rune.SetFactionDirect(run.caster.Faction);
            GenSpawn.Spawn(rune, cell, map);
            CompConcordanceRune comp = rune.TryGetComp<CompConcordanceRune>();
            if (comp != null) comp.InitializeRune(run.caster, Mathf.RoundToInt(run.Time(durationSeconds) * 60f), run.potency);
            FleckMaker.ThrowLightningGlow(cell.ToVector3Shifted(), map, 1.2f);
        }
    }

    public class SpellEffect_DetonateRunes : SpellEffect
    {
        public float mapWideRadius = 35f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            var runes = map.listerThings.AllThings
                .Where(t => t.Spawned && t.TryGetComp<CompConcordanceRune>() != null)
                .Where(t => (t.Position.ToVector3Shifted() - PosOf(run, moment)).MagnitudeHorizontal() <= mapWideRadius)
                .ToList();
            foreach (Thing t in runes)
            {
                t.TryGetComp<CompConcordanceRune>()?.Detonate(true);
            }
        }
    }

    public class SpellEffect_WeaponEmpower : SpellEffect
    {
        public float radius = 0f;
        public float durationSeconds = 60f;
        public float repairAmount = 25f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            float secs = run.Time(durationSeconds);
            if (radius <= 0.01f)
            {
                Pawn target = EffectUtil.HitThing(run, moment) as Pawn ?? run.caster;
                if (target != null) EmpowerOne(target, secs);
                return;
            }
            float r = run.Size(radius);
            Vector3 center = PosOf(run, moment);
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == null || p.Dead || (run.caster != null && p.HostileTo(run.caster))) continue;
                if ((p.Position.ToVector3Shifted() - center).MagnitudeHorizontal() > r) continue;
                EmpowerOne(p, secs);
            }
        }

        private void EmpowerOne(Pawn p, float secs)
        {
            AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_WeaponEmpower, secs, 1f);
            Thing eq = p.equipment?.Primary;
            if (eq != null && eq.def.useHitPoints)
                eq.HitPoints = Mathf.Min(eq.MaxHitPoints, eq.HitPoints + Mathf.RoundToInt(repairAmount));
            FleckMaker.ThrowLightningGlow(p.Position.ToVector3Shifted(), p.Map, 1.0f);
        }
    }

    // =========================================================================
    // 5. Tether (Mana Transfer / Siphon & Lifelink)
    // =========================================================================

    public class SpellEffect_ManaTransfer : SpellEffect
    {
        public float amount = 60f;
        public bool siphonFromEnemy = false;
        public float radius = 0f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn caster = run.caster;
            CompManaCast cMana = caster?.TryGetComp<CompManaCast>();
            if (caster == null || cMana == null) return;
            float transfer = run.Power(amount);

            if (siphonFromEnemy)
            {
                Pawn target = EffectUtil.HitThing(run, moment) as Pawn;
                if (target == null) return;
                CompManaCast tMana = target.TryGetComp<CompManaCast>();
                if (tMana != null)
                {
                    float drained = Mathf.Min(transfer, tMana.Mana);
                    tMana.SetMana(tMana.Mana - drained);
                    cMana.SetMana(cMana.Mana + drained * 0.85f);
                }
                else
                {
                    cMana.SetMana(cMana.Mana + transfer * 0.35f);
                }
                AwakeningAndControlUtil.AddTimedHediff(target, ConcordanceDefOf.MOC_ManaSiphoned, run.Time(20f), 1f);
                target.stances?.stunner?.StunFor(90, caster, false, true);
                return;
            }

            if (radius > 0.01f && run.map != null)
            {
                float r = run.Size(radius);
                Vector3 center = PosOf(run, moment);
                foreach (Pawn p in run.map.mapPawns.AllPawnsSpawned)
                {
                    if (p == caster || p.Dead || p.HostileTo(caster)) continue;
                    if ((p.Position.ToVector3Shifted() - center).MagnitudeHorizontal() > r) continue;
                    CompManaCast ally = p.TryGetComp<CompManaCast>();
                    if (ally != null) ally.SetMana(ally.Mana + transfer * 0.6f);
                }
            }
            else
            {
                Pawn allyPawn = EffectUtil.HitThing(run, moment) as Pawn;
                CompManaCast ally = allyPawn?.TryGetComp<CompManaCast>();
                if (ally != null) ally.SetMana(ally.Mana + transfer);
            }
        }
    }

    public class SpellEffect_Lifelink : SpellEffect
    {
        public float durationSeconds = 45f;
        public float shareFraction = 0.45f;
        public float radius = 0f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn caster = run.caster;
            GameComponent_Concordance gc = GameComponent_Concordance.Self;
            if (caster == null || gc == null) return;
            float secs = run.Time(durationSeconds);
            int expireTick = Find.TickManager.TicksGame + Mathf.RoundToInt(secs * 60f);

            if (radius > 0.01f && run.map != null)
            {
                float r = run.Size(radius);
                Vector3 center = PosOf(run, moment);
                foreach (Pawn p in run.map.mapPawns.AllPawnsSpawned)
                {
                    if (p == caster || p.Dead || p.HostileTo(caster)) continue;
                    if ((p.Position.ToVector3Shifted() - center).MagnitudeHorizontal() > r) continue;
                    gc.RegisterLifelink(p, caster, shareFraction, expireTick);
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_Lifelinked, secs, 1f);
                }
                return;
            }

            Pawn target = EffectUtil.HitThing(run, moment) as Pawn;
            if (target == null || target == caster) return;
            gc.RegisterLifelink(target, caster, shareFraction, expireTick);
            AwakeningAndControlUtil.AddTimedHediff(target, ConcordanceDefOf.MOC_Lifelinked, secs, 1f);
        }
    }

    // =========================================================================
    // 6. Dream (Rest, Joy & Lucid Recovery)
    // =========================================================================

    public class SpellEffect_LucidRefresh : SpellEffect
    {
        public float radius = 0f;
        public float restGain = 0.45f;
        public float joyGain = 0.40f;
        public bool grantBliss = true;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            if (radius <= 0.01f)
            {
                Pawn target = EffectUtil.HitThing(run, moment) as Pawn ?? run.caster;
                if (target != null) RefreshOne(run, target);
                return;
            }
            float r = run.Size(radius);
            Vector3 center = PosOf(run, moment);
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned)
            {
                if (p == null || p.Dead || (run.caster != null && p.HostileTo(run.caster))) continue;
                if ((p.Position.ToVector3Shifted() - center).MagnitudeHorizontal() > r) continue;
                RefreshOne(run, p);
            }
        }

        private void RefreshOne(SpellRun run, Pawn p)
        {
            if (p.needs?.rest != null) p.needs.rest.CurLevel = Mathf.Min(1f, p.needs.rest.CurLevel + restGain);
            if (p.needs?.joy != null) p.needs.joy.CurLevel = Mathf.Min(1f, p.needs.joy.CurLevel + joyGain);
            if (p.InMentalState) p.mindState?.mentalStateHandler?.CurState?.RecoverFromState();
            if (grantBliss) AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_LucidBliss, run.Time(90f), 1f);
            if (ConcordanceDefOf.MOC_Thought_LucidDream != null)
                p.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_LucidDream);
        }
    }

    // =========================================================================
    // 7. Alchemy (Transmute stone/slag to useful silver/steel)
    // =========================================================================

    public class SpellEffect_TransmuteSilver : SpellEffect
    {
        public float radius = 4.5f;
        public ThingDef outputThing;
        public int countPerChunk = 25;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            ThingDef resultDef = outputThing ?? ThingDefOf.Silver;
            float r = run.Size(radius);
            Vector3 center = PosOf(run, moment);

            var chunks = map.listerThings.ThingsInGroup(ThingRequestGroup.Chunk)
                .Where(t => t.Spawned && (t.Position.ToVector3Shifted() - center).MagnitudeHorizontal() <= r)
                .Take(6)
                .ToList();
            foreach (Thing ch in chunks)
            {
                IntVec3 pos = ch.Position;
                ch.Destroy(DestroyMode.Vanish);
                Thing outThing = ThingMaker.MakeThing(resultDef);
                outThing.stackCount = Mathf.Min(outThing.def.stackLimit, countPerChunk);
                GenPlace.TryPlaceThing(outThing, pos, map, ThingPlaceMode.Near);
            }
            FleckMaker.ThrowDustPuffThick(center, map, 2.5f, new Color(0.45f, 0.82f, 0.30f));
        }

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            ManaCastUtility.DrawArea(ctx, CellOf(aim), ctx.Size(radius));
        }
    }

    // =========================================================================
    // 8. Oath (Legal Apprentice Awakening & God Mandate)
    // =========================================================================

    public class SpellEffect_ApprenticeAwaken : SpellEffect
    {
        public int bonusPoints = 2;
        public float heatReduction = 0.25f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn target = EffectUtil.HitThing(run, moment) as Pawn;
            if (target == null || target.Dead) return;
            if (run.caster != null && target.HostileTo(run.caster)) return;

            AwakeningAndControlUtil.LegalAwaken(target, bonusPoints, 4f, heatReduction, null, true, "oath_spell");
            FleckMaker.ThrowLightningGlow(target.Position.ToVector3Shifted(), target.Map, 1.8f);
        }
    }

    public class SpellEffect_ConcordanceMandate : SpellEffect
    {
        public float radius = 14f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            float r = run.Size(radius);
            Vector3 center = PosOf(run, moment);
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == null || p.Dead || (p.Position.ToVector3Shifted() - center).MagnitudeHorizontal() > r) continue;
                if (run.caster != null && p.HostileTo(run.caster))
                {
                    AwakeningAndControlUtil.ApplySedation(p, 0.88f * ConcordanceMod.Settings.nonLethalSedatePower);
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_TruceSilence, run.Time(35f), 1f);
                    AwakeningAndControlUtil.MarkForCapture(p);
                }
                else
                {
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_SwornShield, run.Time(60f), 1f);
                    AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_BannerUnity, run.Time(60f), 1f);
                    if (p.InMentalState) p.mindState?.mentalStateHandler?.CurState?.RecoverFromState();
                    CompManaCore core = p.TryGetComp<CompManaCore>();
                    if (core != null && !core.IsMage && p.Faction == Faction.OfPlayer && Rand.Chance(0.35f))
                    {
                        AwakeningAndControlUtil.LegalAwaken(p, 1, 2f, 0.1f, null, false, "mandate");
                    }
                }
            }
            FleckMaker.ThrowLightningGlow(center, map, 4.5f);
        }

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            ManaCastUtility.DrawArea(ctx, CellOf(aim), ctx.Size(radius));
        }
    }
}
