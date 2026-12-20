using System;
using System.Collections.Generic;
using System.Linq;
using ManaOdyssey;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ManaOdysseyConcordance
{
    // =========================================================================
    // Resolve, Voluntary Surrender, Word Reputation & Convoy Utility
    // =========================================================================

    public static class ResolveUtility
    {
        public static float ComputeResolve(Pawn p)
        {
            if (p == null || p.Dead || p.Map == null) return 100f;
            float r = 75f;

            // HP factor (wounded enemies lose resolve faster)
            float hp = p.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
            if (hp < 0.9f) r -= (0.9f - hp) * 65f;

            // Lost primary weapon
            if (p.equipment?.Primary == null) r -= 18f;

            // Pain / tiredness
            r -= (p.health?.hediffSet?.PainTotal ?? 0f) * 28f;
            Need_Rest rest = p.needs?.rest;
            if (rest != null && rest.CurLevel < 0.5f) r -= (0.5f - rest.CurLevel) * 24f;

            // Fleeing state
            if (p.mindState?.mentalStateHandler?.CurStateDef == MentalStateDefOf.PanicFlee) r -= 32f;

            // Flanking / Isolation vs nearby squadmates
            int alliesNear = 0;
            int enemiesNear = 0;
            foreach (Pawn other in p.Map.mapPawns.AllPawnsSpawned)
            {
                if (other == p || other.Dead || other.Downed || !other.RaceProps.Humanlike) continue;
                if (other.Position.DistanceTo(p.Position) > 10f) continue;
                if (other.Faction == p.Faction) alliesNear++;
                else if (other.HostileTo(p)) enemiesNear++;
            }
            r += Mathf.Min(alliesNear, 4) * 5.5f;
            r -= Mathf.Min(enemiesNear, 5) * 9.5f;

            // Restraint debuffs pressure resolve heavily even at 100% HP!
            if (p.health?.hediffSet != null)
            {
                if (p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_WeaponJam)) r -= 14f;
                if (p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_Tethered)) r -= 16f;
                if (p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_CaptureMark)) r -= 12f;
                if (p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_Sedated)) r -= 18f;
                if (p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_NightmareWaking)) r -= 10f;
            }

            // Active White Zone (Restraint Mana Domain)
            var activeDomains = HarmonyLib.AccessTools.Field(typeof(ManaDomain), "Active")?.GetValue(null) as IEnumerable<HediffComp_ManaDomain>;
            if (activeDomains != null && activeDomains.Any(d => d != null && d.affinity == "Restraint" && d.Mage != null && d.Mage.Faction == Faction.OfPlayer && d.Covers(p.Position)))
            {
                r -= 18f;
            }

            // Faction Word Reputation (kept promises make foes trust surrender!)
            if (p.Faction != null && GameComponent_Concordance.Self != null)
            {
                float rep = GameComponent_Concordance.Self.GetWordRep(p.Faction);
                r -= Mathf.Clamp(rep, -15f, 25f);
            }

            return Mathf.Clamp(r, 0f, 100f);
        }

        public static bool TrySurrender(Pawn target, Pawn caster, float resolveThreshold = 42f, bool allowHealthy = true)
        {
            if (target == null || target.Dead || !target.RaceProps.Humanlike || !target.HostileTo(Faction.OfPlayer)) return false;
            float hp = target.health?.summaryHealth?.SummaryHealthPercent ?? 1f;
            if (!allowHealthy && hp > 0.65f) return false;

            float resolve = ComputeResolve(target);
            if (resolve > resolveThreshold) return false;

            // Lay down arms peacefully
            if (target.equipment?.Primary != null)
            {
                target.equipment.TryDropEquipment(target.equipment.Primary, out _, target.Position, false);
            }
            Hediff surr = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_Surrendering, target);
            target.health.AddHediff(surr);
            target.jobs?.StopAll(false);
            target.mindState?.mentalStateHandler?.Reset();
            Messages.Message("MOC_Msg_Surrendered".Translate(target.LabelShortCap.Named("PAWN"), Mathf.RoundToInt(resolve).Named("RES")), target, MessageTypeDefOf.PositiveEvent);

            // Attempt to dispatch standard RimWorld Capture job if prison bed & free escort exist
            AssignCaptureEscort(target, caster);
            return true;
        }

        public static bool AssignCaptureEscort(Pawn captive, Pawn preferredEscort = null)
        {
            if (captive?.Map == null || captive.Dead) return false;
            Building_Bed prisonBed = RestUtility.FindBedFor(captive, captive, checkSocialProperness: false, ignoreOtherReservations: false, guestStatus: GuestStatus.Prisoner);
            if (prisonBed == null) return false;

            IEnumerable<Pawn> candidates = captive.Map.mapPawns.FreeColonistsSpawned
                .Where(c => !c.Dead && !c.Downed && c.health.capacities.CapableOf(PawnCapacityDefOf.Manipulation)
                    && c.health.capacities.CapableOf(PawnCapacityDefOf.Moving)
                    && c.CanReserveAndReach(captive, PathEndMode.ClosestTouch, Danger.Some));

            Pawn escort = (preferredEscort != null && candidates.Contains(preferredEscort))
                ? preferredEscort
                : candidates.OrderBy(c => c.Position.DistanceTo(captive.Position)).FirstOrDefault();
            if (escort == null) return false;

            Job job = JobMaker.MakeJob(JobDefOf.Capture, captive, prisonBed);
            job.count = 1;
            escort.jobs.TryTakeOrderedJob(job, JobTag.Misc);
            return true;
        }
    }

    // =========================================================================
    // New Deep SpellEffects — Restraint Full Capture Cycle
    // =========================================================================

    public class SpellEffect_ReadResolve : SpellEffect
    {
        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn target = moment.thing as Pawn;
            if (target == null || target.Dead) return;
            float res = ResolveUtility.ComputeResolve(target);
            float rep = target.Faction != null ? (GameComponent_Concordance.Self?.GetWordRep(target.Faction) ?? 0f) : 0f;
            MoteMaker.ThrowText(target.DrawPos, target.Map, $"Resolve: {res:F0}%", new Color(0.55f, 0.94f, 0.88f), 3.5f);
            Messages.Message("MOC_Msg_ResolveRead".Translate(
                target.LabelShortCap.Named("PAWN"),
                Mathf.RoundToInt(res).Named("RES"),
                (target.equipment?.Primary == null ? "no" : "yes").Named("WPN"),
                Mathf.RoundToInt(rep).Named("REP")), target, MessageTypeDefOf.NeutralEvent);
        }
    }

    public class SpellEffect_OfferSurrender : SpellEffect
    {
        public float radius = 0f;
        public float threshold = 42f;
        public float offerSeconds = 40f;
        public bool allowHealthy = true;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null) return;
            float effThreshold = threshold + (run.level - 1) * 4f;
            IEnumerable<Pawn> targets = radius > 0.1f
                ? map.mapPawns.AllPawnsSpawned.Where(p => p.Position.DistanceTo(moment.pos.ToIntVec3()) <= radius)
                : (moment.thing is Pawn tp ? new[] { tp } : Array.Empty<Pawn>());

            int offered = 0;
            foreach (Pawn p in targets.ToList())
            {
                if (p.Dead || !p.RaceProps.Humanlike || !p.HostileTo(Faction.OfPlayer)) continue;
                Hediff offer = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_SurrenderOffer, p);
                HediffComp_Disappears d = offer.TryGetComp<HediffComp_Disappears>();
                if (d != null) d.ticksToDisappear = Mathf.RoundToInt(offerSeconds * 60f);
                p.health.AddHediff(offer);
                ResolveUtility.TrySurrender(p, run.caster, effThreshold, allowHealthy);
                offered++;
            }
            if (offered > 0) EffectUtil.HitThing(run, moment);
        }

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            if (radius > 0.1f) GenDraw.DrawRadiusRing(aim.cell, radius, new Color(0.55f, 0.94f, 0.88f));
        }
    }

    public class SpellEffect_WeaponJam : SpellEffect
    {
        public float durationSeconds = 12f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn p = moment.thing as Pawn;
            if (p == null || p.Dead || !p.RaceProps.Humanlike) return;
            Hediff h = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_WeaponJam, p);
            HediffComp_Disappears d = h.TryGetComp<HediffComp_Disappears>();
            if (d != null) d.ticksToDisappear = Mathf.RoundToInt(durationSeconds * (1f + 0.15f * (run.level - 1)) * 60f);
            p.health.AddHediff(h);
            p.jobs?.StopAll(false);
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_TetherAnchor : SpellEffect
    {
        public float durationSeconds = 20f;
        public float leashRadius = 3.5f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn p = moment.thing as Pawn;
            if (p == null || p.Dead) return;
            Hediff h = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_Tethered, p);
            HediffComp_Disappears d = h.TryGetComp<HediffComp_Disappears>();
            if (d != null) d.ticksToDisappear = Mathf.RoundToInt(durationSeconds * 60f);
            p.health.AddHediff(h);
            GameComponent_Concordance.Self?.RegisterTether(p, p.Position, leashRadius, Find.TickManager.TicksGame + Mathf.RoundToInt(durationSeconds * 60f));
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_JointCapture : SpellEffect
    {
        public float durationSeconds = 24f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn target = moment.thing as Pawn;
            if (target == null || target.Dead || !target.HostileTo(Faction.OfPlayer)) return;
            Pawn helper = target.Map?.mapPawns.FreeColonistsSpawned
                .Where(c => c != run.caster && !c.Dead && !c.Downed && c.Position.DistanceTo(target.Position) <= 6f)
                .OrderBy(c => c.Position.DistanceTo(target.Position))
                .FirstOrDefault();

            if (helper == null)
            {
                // Still applies strong tether even solo, bonus duration with partner!
                Hediff t = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_Tethered, target);
                target.health.AddHediff(t);
                Messages.Message("MOC_Msg_JointSolo".Translate(target.LabelShortCap.Named("PAWN")), target, MessageTypeDefOf.NeutralEvent);
                return;
            }

            Hediff h = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_JointRestraint, target);
            HediffComp_Disappears d = h.TryGetComp<HediffComp_Disappears>();
            if (d != null) d.ticksToDisappear = Mathf.RoundToInt(durationSeconds * 60f);
            target.health.AddHediff(h);
            if (target.equipment?.Primary != null)
                target.equipment.TryDropEquipment(target.equipment.Primary, out _, target.Position, false);
            ResolveUtility.AssignCaptureEscort(target, helper);
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_ConvoyShield : SpellEffect
    {
        public float durationSeconds = 40f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn target = moment.thing as Pawn ?? run.caster;
            if (target == null || target.Dead) return;
            Hediff h = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_ConvoyShield, target);
            HediffComp_Disappears d = h.TryGetComp<HediffComp_Disappears>();
            if (d != null) d.ticksToDisappear = Mathf.RoundToInt(durationSeconds * 60f);
            target.health.AddHediff(h);
            // Record direction from caster toward aimed cell so first ranged shot from that arc is deflected!
            Vector3 dir = moment.pos - target.DrawPos;
            dir.y = 0f;
            float angle = dir.sqrMagnitude > 0.1f ? dir.AngleFlat() : target.Rotation.AsAngle;
            GameComponent_Concordance.Self?.RegisterConvoyShield(target, angle);
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_FieldTriage : SpellEffect
    {
        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn patient = moment.thing as Pawn;
            if (patient == null || patient.Dead || patient.health == null) return;
            Hediff_Injury worstBleed = patient.health.hediffSet.hediffs
                .OfType<Hediff_Injury>()
                .Where(h => h.Bleeding && h.TendableNow())
                .OrderByDescending(h => h.BleedRate)
                .FirstOrDefault();
            if (worstBleed == null) return;

            Thing med = run.caster?.inventory?.innerContainer?.FirstOrDefault(t => t.def.IsMedicine)
                ?? run.map?.listerThings?.ThingsInGroup(ThingRequestGroup.Medicine)
                    .OrderBy(t => t.Position.DistanceTo(patient.Position))
                    .FirstOrDefault(t => t.Position.DistanceTo(patient.Position) <= 8f);
            float quality = med != null ? med.GetStatValue(StatDefOf.MedicalPotency) : 0.6f;
            if (med != null) med.SplitOff(1).Destroy();
            worstBleed.Tended(quality, quality);
            Hediff pace = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_ConvoyPace, patient);
            patient.health.AddHediff(pace);
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_SafeExitOffer : SpellEffect
    {
        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn target = moment.thing as Pawn;
            if (target == null || target.Dead || !target.HostileTo(Faction.OfPlayer)) return;
            float res = ResolveUtility.ComputeResolve(target);
            if (res > 58f)
            {
                MoteMaker.ThrowText(target.DrawPos, target.Map, $"Too resolute ({res:F0}%)", Color.yellow, 3f);
                return;
            }
            target.mindState?.mentalStateHandler?.TryStartMentalState(MentalStateDefOf.PanicFlee);
            if (target.Faction != null)
            {
                GameComponent_Concordance.Self?.AdjustWordRep(target.Faction, 8f);
                Messages.Message("MOC_Msg_SafeExit".Translate(target.LabelShortCap.Named("PAWN"), target.Faction.Name.Named("FACTION")), target, MessageTypeDefOf.PositiveEvent);
            }
            EffectUtil.HitThing(run, moment);
        }
    }

    // =========================================================================
    // New Deep SpellEffects — Runes Contour Network
    // =========================================================================

    public class SpellEffect_PlaceContourNode : SpellEffect
    {
        public string nodeKind = "Fire"; // Fire | Snare | Heal | Feed | Signal | FireRing | Quarantine
        public string filterMode = "Hostiles"; // Hostiles | Allies | Animals | All
        public int maxNodes = 5;
        public float durationSeconds = 120f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ContourNode");
            if (td == null || run.map == null || !moment.pos.ToIntVec3().InBounds(run.map)) return;
            Thing t = GenSpawn.Spawn(td, moment.pos.ToIntVec3(), run.map);
            CompRuneContourNode c = t.TryGetComp<CompRuneContourNode>();
            if (c != null)
            {
                c.owner = run.caster;
                c.nodeKind = nodeKind;
                c.filterMode = filterMode;
                c.expireTick = Find.TickManager.TicksGame + Mathf.RoundToInt(durationSeconds * 60f);
                c.charge = 100f;
            }
            GameComponent_Concordance.Self?.TrimOldContourNodes(run.caster, maxNodes);
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_TriggerContour : SpellEffect
    {
        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null) return;
            int fired = 0;
            foreach (Thing t in run.map.listerThings.ThingsOfDef(DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ContourNode")).ToList())
            {
                CompRuneContourNode c = t.TryGetComp<CompRuneContourNode>();
                if (c != null && (c.owner == run.caster || c.owner == null))
                {
                    if (c.ManualPulse()) fired++;
                }
            }
            Messages.Message($"Triggered {fired} contour node(s).", run.caster, MessageTypeDefOf.NeutralEvent);
        }
    }

    // =========================================================================
    // New Deep SpellEffects — Mirage & Manual Mirror Facets
    // =========================================================================

    public class SpellEffect_PlaceMirrorFacet : SpellEffect
    {
        public string mode = "Refract"; // Refract | Matte | Solar | Periscope

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_MirrorFacet");
            if (td == null || run.map == null || !moment.pos.ToIntVec3().InBounds(run.map)) return;
            Thing t = GenSpawn.Spawn(td, moment.pos.ToIntVec3(), run.map);
            t.SetFaction(Faction.OfPlayer);
            CompMirrorFacet mf = t.TryGetComp<CompMirrorFacet>();
            if (mf != null) mf.mode = mode;
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_RefractedBeam : SpellEffect
    {
        public float damage = 22f;
        public int splitCount = 1;
        public float healAllies = 0f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            if (map == null || run.caster == null) return;

            ThingDef mirrorDef = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_MirrorFacet");
            Thing bestMirror = null;
            if (mirrorDef != null)
            {
                bestMirror = map.listerThings.ThingsOfDef(mirrorDef)
                    .Where(m => !m.Destroyed && m.Position.DistanceTo(run.caster.Position) <= 18f
                        && GenSight.LineOfSight(run.caster.Position, m.Position, map)
                        && GenSight.LineOfSight(m.Position, moment.pos.ToIntVec3(), map))
                    .OrderBy(m => m.Position.DistanceTo(moment.pos.ToIntVec3()))
                    .FirstOrDefault();
            }

            bool hasDirectLos = GenSight.LineOfSight(run.caster.Position, moment.pos.ToIntVec3(), map);
            if (!hasDirectLos && bestMirror == null)
            {
                MoteMaker.ThrowText(run.caster.DrawPos, map, "No LOS / Mirror", Color.red, 3f);
                return;
            }

            // Draw luminous laser segment(s)
            FleckDef lineEmp = DefDatabase<FleckDef>.GetNamedSilentFail("LineEmp");
            if (bestMirror != null && lineEmp != null)
            {
                FleckMaker.ConnectingLine(run.caster.DrawPos, bestMirror.DrawPos, lineEmp, map, 1.4f);
                FleckMaker.ConnectingLine(bestMirror.DrawPos, moment.pos, lineEmp, map, 1.4f);
            }
            else if (lineEmp != null)
            {
                FleckMaker.ConnectingLine(run.caster.DrawPos, moment.pos, lineEmp, map, 1.2f);
            }

            if (healAllies > 0f)
            {
                foreach (Pawn p in map.mapPawns.AllPawnsSpawned.Where(p => !p.Dead && p.Faction == Faction.OfPlayer && p.Position.DistanceTo(moment.pos.ToIntVec3()) <= 3f))
                {
                    Hediff_Injury inj = p.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault();
                    if (inj != null) inj.Heal(healAllies);
                }
                return;
            }

            var targets = map.mapPawns.AllPawnsSpawned
                .Where(p => !p.Dead && p.HostileTo(Faction.OfPlayer) && p.Position.DistanceTo(moment.pos.ToIntVec3()) <= (splitCount > 1 ? 4.5f : 1.5f))
                .Take(Mathf.Max(1, splitCount))
                .ToList();
            float perDmg = damage * (bestMirror != null ? 1.15f : 1f) / Mathf.Max(1, targets.Count);
            foreach (Pawn t in targets)
            {
                t.TakeDamage(new DamageInfo(DamageDefOf.Burn, perDmg, 0.35f, -1f, run.caster));
            }
            EffectUtil.HitThing(run, moment);
        }
    }

    // =========================================================================
    // New Deep SpellEffects — Alchemy Field Reactions & Medicine
    // =========================================================================

    public class SpellEffect_TarStrip : SpellEffect
    {
        public float length = 3f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_TarPatch");
            if (td == null || run.map == null) return;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(moment.pos.ToIntVec3(), length * 0.6f, true))
            {
                if (!c.InBounds(run.map) || !c.Walkable(run.map)) continue;
                if (c.GetFirstThing(run.map, td) == null)
                    GenSpawn.Spawn(td, c, run.map);
            }
            EffectUtil.HitThing(run, moment);
        }

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            GenDraw.DrawRadiusRing(aim.cell, length * 0.6f, new Color(0.45f, 0.38f, 0.24f));
        }
    }

    public class SpellEffect_TarTransform : SpellEffect
    {
        public float radius = 5f;
        public string mode = "Smoke"; // Smoke | Harden | Clear

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            ThingDef tarDef = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_TarPatch");
            ThingDef wallDef = DefDatabase<ThingDef>.GetNamedSilentFail("MO_Earth_ConjuredWall") ?? ThingDefOf.Wall;
            if (tarDef == null || run.map == null) return;

            int count = 0;
            foreach (IntVec3 c in GenRadial.RadialCellsAround(moment.pos.ToIntVec3(), radius > 0.1f ? radius : 5f, true))
            {
                if (!c.InBounds(run.map)) continue;
                Thing tar = c.GetFirstThing(run.map, tarDef);
                if (tar == null) continue;
                tar.Destroy();
                count++;
                if (mode == "Smoke")
                {
                    GasUtility.AddGas(c, run.map, GasType.BlindSmoke, 3.0f);
                }
                else if (mode == "Harden" && c.Standable(run.map))
                {
                    GenSpawn.Spawn(wallDef, c, run.map);
                }
            }
            if (count > 0) EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_AcidPaste : SpellEffect
    {
        public float radius = 2f;
        public float dmgFactor = 0.55f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null) return;
            DamageDef acidDef = DefDatabase<DamageDef>.GetNamedSilentFail("AcidBurn") ?? DamageDefOf.Burn;
            foreach (Thing t in GenRadial.RadialDistinctThingsAround(moment.pos.ToIntVec3(), run.map, radius > 0.1f ? radius : 2f, true).ToList())
            {
                if (t is Building && t.def.useHitPoints)
                {
                    t.TakeDamage(new DamageInfo(acidDef, t.MaxHitPoints * dmgFactor * 0.45f, 1f, -1f, run.caster));
                }
            }
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_BloodPurify : SpellEffect
    {
        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn p = moment.thing as Pawn ?? run.caster;
            if (p?.health == null) return;
            Hediff tox = p.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.ToxicBuildup);
            if (tox != null) tox.Severity = Mathf.Max(0f, tox.Severity - 0.55f);
            HediffDef amp = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_AntidoteDepot");
            ThingDef emptyAmp = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_EmptyAmpoule");
            if (emptyAmp != null && p.Map != null)
            {
                Thing t = ThingMaker.MakeThing(emptyAmp);
                GenPlace.TryPlaceThing(t, p.Position, p.Map, ThingPlaceMode.Near);
            }
            EffectUtil.HitThing(run, moment);
        }
    }

    // =========================================================================
    // New Deep SpellEffects — Dream Resource, Nightmares, Quiet Night, Wake Debt
    // =========================================================================

    public class SpellEffect_ReadDreamMark : SpellEffect
    {
        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn p = moment.thing as Pawn;
            if (p == null) return;
            float rest = (p.needs?.rest?.CurLevel ?? 1f) * 100f;
            MoteMaker.ThrowText(p.DrawPos, p.Map, $"Rest: {rest:F0}%", new Color(0.66f, 0.50f, 1f), 3.5f);
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_NightmareStrike : SpellEffect
    {
        public float drainRest = 0.14f;
        public float threshold = 0.65f;
        public float durationSeconds = 20f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn p = moment.thing as Pawn;
            if (p == null || p.Dead || !p.RaceProps.Humanlike) return;
            if (p.needs?.rest != null) p.needs.rest.CurLevel = Mathf.Max(0f, p.needs.rest.CurLevel - drainRest);
            if ((p.needs?.rest?.CurLevel ?? 0f) <= threshold)
            {
                Hediff nm = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_NightmareWaking, p);
                HediffComp_Disappears d = nm.TryGetComp<HediffComp_Disappears>();
                if (d != null) d.ticksToDisappear = Mathf.RoundToInt(durationSeconds * 60f);
                p.health.AddHediff(nm);
            }
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_FalseShout : SpellEffect
    {
        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn p = moment.thing as Pawn;
            if (p == null || p.Dead || !p.HostileTo(Faction.OfPlayer)) return;
            p.jobs?.StopAll(false);
            p.stances?.stunner?.StunFor(90, run.caster, addBattleLog: false);
            IntVec3 fearCell = GameComponent_Concordance.Self?.GetLastTraumaCell(p) ?? run.caster.Position;
            IntVec3 away = CellFinder.RandomClosewalkCellNear(p.Position + (p.Position - fearCell), p.Map, 3);
            if (away.IsValid && away.InBounds(p.Map))
            {
                Job go = JobMaker.MakeJob(JobDefOf.Goto, away);
                p.jobs?.StartJob(go, JobCondition.InterruptForced);
            }
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_QuietNight : SpellEffect
    {
        private static readonly string[] ClearedThoughts =
        {
            "ObservedLayingCorpse", "ObservedLayingRottingCorpse", "SleptInCold", "SleptInHeat", "SleptOutside", "SleptOnGround"
        };

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn p = moment.thing as Pawn ?? run.caster;
            MemoryThoughtHandler mem = p?.needs?.mood?.thoughts?.memories;
            if (mem == null) return;
            int removed = 0;
            foreach (string defName in ClearedThoughts)
            {
                ThoughtDef td = DefDatabase<ThoughtDef>.GetNamedSilentFail(defName);
                if (td != null && mem.Memories.Any(m => m.def == td))
                {
                    mem.RemoveMemoriesOfDef(td);
                    removed++;
                    break; // one heavy memory per cast
                }
            }
            MoteMaker.ThrowText(p.DrawPos, p.Map, removed > 0 ? "Memory eased" : "Restful", new Color(0.75f, 0.65f, 1f), 3f);
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_BorrowWake : SpellEffect
    {
        public float restGain = 0.25f;
        public float durationSeconds = 40f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn p = moment.thing as Pawn ?? run.caster;
            if (p?.needs?.rest == null) return;
            float actual = Mathf.Min(restGain, 1f - p.needs.rest.CurLevel);
            p.needs.rest.CurLevel += actual;
            Hediff h = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_BorrowedWake, p);
            HediffComp_Disappears d = h.TryGetComp<HediffComp_Disappears>();
            if (d != null) d.ticksToDisappear = Mathf.RoundToInt(durationSeconds * 60f);
            p.health.AddHediff(h);
            GameComponent_Concordance.Self?.RegisterDreamDebt(p, actual, Find.TickManager.TicksGame + Mathf.RoundToInt(durationSeconds * 60f));
            EffectUtil.HitThing(run, moment);
        }
    }

    // =========================================================================
    // New Deep SpellEffects — Conditional Oaths & Mana Loans
    // =========================================================================

    public class SpellEffect_ConditionalOath : SpellEffect
    {
        public string oathKind = "HoldGround"; // HoldGround | StayByCaster | WorkOrder
        public float checkRadius = 3f;
        public float durationSeconds = 35f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn target = moment.thing as Pawn ?? run.caster;
            if (target == null || target.Dead) return;
            if (target.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_BrokenOath))
            {
                MoteMaker.ThrowText(target.DrawPos, target.Map, "Oathblocked!", Color.red, 3f);
                return;
            }

            float bonusR = 0f;
            ThingDef lectern = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_OathLectern");
            if (lectern != null && run.caster?.Map != null)
            {
                if (run.caster.Map.listerThings.ThingsOfDef(lectern).Any(l => l.Position.DistanceTo(run.caster.Position) <= 4f))
                    bonusR = 1f;
            }

            int exp = Find.TickManager.TicksGame + Mathf.RoundToInt(durationSeconds * 60f);
            HediffDef hd = oathKind == "WorkOrder" ? ConcordanceDefOf.MOC_OathWork : ConcordanceDefOf.MOC_OathHold;
            Hediff h = HediffMaker.MakeHediff(hd, target);
            HediffComp_Disappears d = h.TryGetComp<HediffComp_Disappears>();
            if (d != null) d.ticksToDisappear = Mathf.RoundToInt(durationSeconds * 60f);
            target.health.AddHediff(h);

            string jobName = target.CurJobDef?.defName ?? "";
            GameComponent_Concordance.Self?.RegisterOath(target, run.caster, oathKind, target.Position, checkRadius + bonusR, jobName, 0f, exp);
            EffectUtil.HitThing(run, moment);
        }
    }

    public class SpellEffect_ManaLoan : SpellEffect
    {
        public float loanAmount = 25f;
        public float durationSeconds = 35f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Pawn target = moment.thing as Pawn;
            if (target == null || target == run.caster) return;
            CompManaCast targetMana = target.TryGetComp<CompManaCast>();
            if (targetMana == null) return;
            targetMana.SetMana(targetMana.Mana + loanAmount);
            Hediff h = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_OathManaLoan, target);
            HediffComp_Disappears d = h.TryGetComp<HediffComp_Disappears>();
            if (d != null) d.ticksToDisappear = Mathf.RoundToInt(durationSeconds * 60f);
            target.health.AddHediff(h);
            GameComponent_Concordance.Self?.RegisterOath(target, run.caster, "ManaLoan", target.Position, 0f, "", loanAmount, Find.TickManager.TicksGame + Mathf.RoundToInt(durationSeconds * 60f));
            EffectUtil.HitThing(run, moment);
        }
    }

    // =========================================================================
    // DLC Synergy SpellEffect — Mech Mana Charge (Biotech)
    // =========================================================================

    public class SpellEffect_MechManaCharge : SpellEffect
    {
        public float radius = 4f;
        public float healAmount = 35f;

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            if (run.map == null) return;
            NeedDef mechEnergy = DefDatabase<NeedDef>.GetNamedSilentFail("MechEnergy");
            foreach (Pawn p in run.map.mapPawns.AllPawnsSpawned.Where(p => p.RaceProps.IsMechanoid && p.Faction == Faction.OfPlayer && p.Position.DistanceTo(moment.pos.ToIntVec3()) <= (radius > 0.1f ? radius : 4f)))
            {
                Need en = mechEnergy != null ? p.needs?.TryGetNeed(mechEnergy) : null;
                if (en != null) en.CurLevel = Mathf.Min(en.MaxLevel, en.CurLevel + 0.35f);
                Hediff_Injury inj = p.health.hediffSet.hediffs.OfType<Hediff_Injury>().FirstOrDefault();
                if (inj != null) inj.Heal(healAmount);
            }
            EffectUtil.HitThing(run, moment);
        }
    }
}
