using System;
using System.Collections.Generic;
using System.Linq;
using ManaOdyssey;
using ManaOdyssey.Variants;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ManaOdysseyConcordance
{
    // Each technique operates on the chosen area. Effects never store cast state
    // on SpellEffect instances, which are shared by all casters.
    public partial class SpellEffect_ConcordanceTechnique : SpellEffect
    {
        public string technique;
        public float radius = 4f;
        public bool single;

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim)
        {
            if (!single) ManaCastUtility.DrawArea(ctx, CellOf(aim), ctx.Size(radius));
        }

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            Map map = run.map;
            Pawn caster = run.caster;
            if (map == null || caster == null || !caster.Spawned) return;
            IntVec3 center = PosOf(run, moment).ToIntVec3();
            if (!center.InBounds(map)) return;
            float reach = Mathf.Clamp(run.Size(radius), 1f, 10f);
            var pawns = map.mapPawns.AllPawnsSpawned
                .Where(p => !p.Dead && p.Position.DistanceTo(center) <= reach).ToList();
            if (single) pawns = run.targetThing is Pawn selected && selected.Spawned && selected.Map == map
                ? new List<Pawn> { selected } : new List<Pawn>();
            var friends = pawns.Where(p => p == caster || p.Faction == caster.Faction && p.Faction != null
                || caster.Faction == Faction.OfPlayer && p.IsPrisonerOfColony).ToList();
            var foes = pawns.Where(p => p.HostileTo(caster)).ToList();
            var cells = GenRadial.RadialCellsAround(center, reach, true).Where(c => c.InBounds(map)).ToList();
            var things = cells.SelectMany(c => map.thingGrid.ThingsListAt(c)).Distinct().ToList();
            var buildings = things.OfType<Building>().Where(b => b.def.useHitPoints && b.HitPoints < b.MaxHitPoints).ToList();
            var animals = friends.Where(p => p.RaceProps.Animal).ToList();
            var humans = friends.Where(p => p.RaceProps.Humanlike).ToList();

            switch (technique)
            {
                case "Isolated": foreach (var p in foes.Where(p => foes.Count(q => q != p && q.Position.DistanceTo(p.Position) <= 3f) == 0)) Stun(p, caster, 180); break;
                case "Crossfire":
                    foreach (var p in foes.Where(p => humans.Count(q => q.Position.DistanceTo(p.Position) <= 4f) >= 2))
                        p.jobs?.StopAll(false);
                    break;
                case "Custody": foreach (var p in humans.Where(p => p.IsPrisoner && p.InMentalState)) Recover(p); break;

                case "Masonry": foreach (var b in buildings.OrderBy(b => b.HitPoints / (float)b.MaxHitPoints).Take(3)) Repair(b, 45); break;
                case "LoadShare":
                    if (buildings.Count > 1)
                    {
                        var weak = buildings.OrderBy(b => b.HitPoints / (float)b.MaxHitPoints).First();
                        var donor = buildings.OrderByDescending(b => b.HitPoints).First();
                        int amount = Mathf.Min(30, Mathf.Min(donor.HitPoints - 1, weak.MaxHitPoints - weak.HitPoints));
                        if (weak != donor && amount > 0) { donor.HitPoints -= amount; weak.HitPoints += amount; }
                    }
                    break;
                case "Firebreak": foreach (var fire in things.OfType<Fire>().Take(5)) fire.Destroy(); break;

                case "Distill":
                    var filth = things.OfType<Filth>().Where(f => !f.Destroyed).Take(5).ToList();
                    if (filth.Count == 5)
                    {
                        var medicine = ThingMaker.MakeThing(ThingDefOf.MedicineHerbal);
                        if (GenPlace.TryPlaceThing(medicine, center, map, ThingPlaceMode.Near))
                            foreach (var f in filth) f.Destroy();
                    }
                    break;
                case "Detox": foreach (var p in friends) ReduceHediff(p, "ToxicBuildup", 0.18f); break;
                case "Coagulate": foreach (var p in friends.Where(p => p.health.hediffSet.BleedRateTotal > 0f)) HealWound(p, 4f, true); break;

                case "Horizon": foreach (var p in foes.OrderBy(p => p.Position.DistanceTo(center)).Take(4)) Shift(p, center, map, true, caster); break;
                case "Repulsion": foreach (var p in foes.Where(p => p.Position.DistanceTo(center) < 3f).Take(4)) Shift(p, center, map, false, caster); break;
                case "GravityWell": ConcordanceDelayed.Add(map, center, caster, "GravityWell", 180, reach); break;

                case "FalseTrail":
                    foreach (var p in foes.Where(p => p.CurJob?.targetA.Thing == caster))
                        p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, center), JobTag.Misc);
                    break;
                case "Exchange":
                    var partner = humans.Where(p => p != caster && !p.Downed).OrderBy(p => p.Position.DistanceTo(center)).FirstOrDefault();
                    if (partner != null) Swap(caster, partner);
                    break;
                case "BreakPursuit":
                    foreach (var p in foes.Where(p => p.CurJob?.targetA.Thing == caster)) p.jobs.StopAll(false);
                    break;

                case "AlarmSeal": ConcordanceDelayed.Add(map, center, caster, "AlarmSeal", 180, reach); break;
                case "RepairSeal": ConcordanceDelayed.Add(map, center, caster, "RepairSeal", 240, reach); break;
                case "MercySeal": ConcordanceDelayed.Add(map, center, caster, "MercySeal", 180, reach); break;

                case "RestRelay": BalanceNeed(friends.Select(p => p.needs?.rest).Where(n => n != null).Cast<Need>().ToList()); break;
                case "FoodRelay":
                    foreach (var p in friends.Where(p => p != caster && p.needs?.food != null).OrderBy(p => p.needs.food.CurLevelPercentage).Take(3))
                        TransferNeed(caster.needs?.food, p.needs.food, 0.08f);
                    break;
                case "JoyRelay":
                    AverageNeeds(friends.Select(p => p.needs?.joy).Where(n => n != null).Cast<Need>().ToList());
                    break;

                case "LucidWake": ConcordanceDelayed.Add(map, center, caster, "LucidWake", 180, reach); break;
                case "DreamCatch": foreach (var p in foes.Where(p => p.needs?.rest != null && p.needs.rest.CurLevelPercentage < 0.35f)) Stun(p, caster, 240); break;
                case "SleepDebt":
                    if (caster.needs?.rest != null)
                        foreach (var p in friends.Where(p => p != caster && p.needs?.rest != null)) TransferRest(caster, p, 0.15f);
                    break;

                case "PrisonerMercy":
                    foreach (var p in friends.Where(p => p.IsPrisonerOfColony && p.guest != null))
                        p.guest.resistance = Mathf.Max(0f, p.guest.resistance - 0.5f);
                    break;
                case "OathSanctuary": foreach (var p in humans.Where(p => p.Downed)) HealWound(p, 3f, true); break;
                case "Reconcile": foreach (var p in humans.Where(p => p.InMentalState && !p.Downed)) Recover(p); break;

                case "AstralOrbit":
                    var orbit = friends.Where(p => !p.Downed).OrderBy(p => p.Position.DistanceTo(center)).Take(4).ToList();
                    if (orbit.Count >= 3)
                    {
                        var positions = orbit.Select(p => p.Position).ToList();
                        for (int i = 0; i < orbit.Count; i++) orbit[i].Position = positions[(i + 1) % orbit.Count];
                        foreach (var p in orbit) p.Notify_Teleported(true, true);
                    }
                    break;
                case "AstralPair":
                    var pair = humans.Where(p => p != caster && !p.Downed).OrderBy(p => p.Position.DistanceTo(center)).Take(2).ToList();
                    if (pair.Count == 2) Swap(pair[0], pair[1]);
                    break;
                case "AstralBeacon": ConcordanceDelayed.Add(map, caster.Position, caster, "AstralBeacon", 480, 1.5f); break;
                case "GateLanding": foreach (var p in friends.Where(p => p != caster && !p.Downed).Take(3)) MoveNear(p, center, map, 2f); break;
                case "ReturnGate": MoveNear(caster, center, map, 1.5f); break;
                case "Extraction": foreach (var p in friends.Where(p => p.Downed).Take(2)) MoveNear(p, caster.Position, map, 2f); break;

                case "MagneticDisarm":
                    foreach (var p in foes.Where(p => p.equipment?.Primary != null && p.Position.DistanceTo(center) <= 2f))
                        p.equipment.TryDropEquipment(p.equipment.Primary, out _, p.Position, false);
                    break;
                case "MetalRepair":
                    foreach (var b in buildings.Where(b => b.Stuff != null && b.Stuff.stuffProps?.categories != null).Take(2)) Repair(b, 25);
                    break;
                case "MetalGather":
                    foreach (var item in things.Where(t => t.def.category == ThingCategory.Item && t.def.useHitPoints && t.Stuff != null).Take(3))
                        MoveItem(item, caster.Position, map);
                    break;

                case "Rainbreak":
                    var rain = DefDatabase<WeatherDef>.GetNamedSilentFail("Rain");
                    if (rain != null) map.weatherManager.TransitionTo(rain);
                    break;
                case "StormShelter": foreach (var p in friends.Where(p => p.Position.Roofed(map))) HealWound(p, 2f, true); break;
                case "GustClear": foreach (var f in things.OfType<Filth>().Take(12)) f.Destroy(); break;

                case "Mentor":
                    var teacher = humans.Where(p => p.skills != null).OrderByDescending(p => p.skills.skills.Sum(s => s.Level)).FirstOrDefault();
                    if (teacher != null)
                        foreach (var pupil in humans.Where(p => p != teacher && p.skills != null))
                        {
                            var lesson = teacher.skills.skills.Where(s => !s.TotallyDisabled && pupil.skills.GetSkill(s.def).Level + 2 < s.Level)
                                .OrderByDescending(s => s.Level - pupil.skills.GetSkill(s.def).Level).FirstOrDefault();
                            if (lesson != null) pupil.skills.Learn(lesson.def, 120f, true);
                        }
                    break;
                case "StudyCircle":
                    foreach (var p in humans.Where(p => p.skills != null))
                    {
                        var lesson = p.skills.skills.Where(s => !s.TotallyDisabled && s.Level < 20).OrderBy(s => s.Level).FirstOrDefault();
                        if (lesson != null) p.skills.Learn(lesson.def, 60f, true);
                    }
                    break;
                case "RecordWounds": ConcordanceDelayed.Add(map, center, caster, "RecordWounds", 240, reach); break;

                case "HerdCall":
                    foreach (var p in animals.Where(p => !p.Downed && p != caster))
                        p.jobs?.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, center), JobTag.Misc);
                    break;
                case "WildMend": foreach (var p in animals) HealWound(p, 5f, false); break;
                case "TameFrenzy": foreach (var p in pawns.Where(p => p.RaceProps.Animal && p.InMentalState)) Recover(p); break;

                case "SteamQuench":
                    foreach (var p in friends) ReduceHediff(p, "Heatstroke", 0.15f);
                    break;
                case "SteamVent": foreach (var p in foes.Where(p => p.IsBurning())) Stun(p, caster, 180); break;
                case "SteamWash": foreach (var f in things.OfType<Filth>().Where(f => f.def == ThingDefOf.Filth_Blood).Take(10)) f.Destroy(); break;

                case "SanctuaryMend": foreach (var p in friends.OrderByDescending(p => p.health.summaryHealth.SummaryHealthPercent).Reverse().Take(3)) HealWound(p, 4f, false); break;
                case "SanctuaryClear": foreach (var p in friends) { ReduceHediff(p, "Heatstroke", 0.1f); ReduceHediff(p, "Hypothermia", 0.1f); } break;
                case "SanctuaryShelter": foreach (var p in friends.Where(p => p.Downed)) MoveNear(p, caster.Position, map, 2f); break;

                case "InkAlarm": ConcordanceDelayed.Add(map, center, caster, "InkAlarm", 300, reach); break;
                case "InkRestoration": ConcordanceDelayed.Add(map, center, caster, "InkRestoration", 360, reach); break;
                case "InkMasonry": ConcordanceDelayed.Add(map, center, caster, "InkMasonry", 360, reach); break;
            }
            if (run.level >= 3)
                ApplyMastery(run, center, pawns, friends, foes, humans, animals, things, buildings);
            string school = run.spell?.affinity;
            var variant = school == null ? null : DefDatabase<AffinityVariantDef>.GetNamedSilentFail(school);
            ConcordanceDelayed.Glyph(map, center, variant?.parent ?? school, technique);
        }

        internal static void Stun(Pawn p, Pawn caster, int ticks)
        {
            if (p?.stances?.stunner != null && !p.Dead) p.stances.stunner.StunFor(ticks, caster, false, true);
        }
        internal static void Repair(Building b, int amount)
        {
            if (b != null && !b.Destroyed) b.HitPoints = Mathf.Min(b.MaxHitPoints, b.HitPoints + amount);
        }
        internal static void Recover(Pawn p) { p.mindState?.mentalStateHandler?.CurState?.RecoverFromState(); }
        internal static void ReduceHediff(Pawn p, string name, float amount)
        {
            var def = DefDatabase<HediffDef>.GetNamedSilentFail(name);
            if (def == null) return;
            var h = p.health?.hediffSet?.GetFirstHediffOfDef(def);
            if (h == null) return;
            h.Severity -= amount;
            if (h.Severity <= 0f) p.health.RemoveHediff(h);
        }
        internal static void HealWound(Pawn p, float amount, bool bleedingOnly)
        {
            var wound = p.health.hediffSet.hediffs.OfType<Hediff_Injury>()
                .Where(h => !bleedingOnly || h.BleedRate > 0f).OrderByDescending(h => h.Severity).FirstOrDefault();
            wound?.Heal(amount);
        }
        internal static void BalanceNeed(List<Need> needs)
        {
            if (needs.Count < 2) return;
            var low = needs.OrderBy(n => n.CurLevelPercentage).First();
            var high = needs.OrderByDescending(n => n.CurLevelPercentage).First();
            if (low == high) return;
            float amount = Mathf.Min(0.12f, Mathf.Min(high.CurLevel, low.MaxLevel - low.CurLevel));
            if (amount <= 0f || high.CurLevelPercentage <= low.CurLevelPercentage + 0.05f) return;
            high.CurLevel -= amount;
            low.CurLevel += amount;
        }
        internal static void TransferRest(Pawn a, Pawn b, float max)
        {
            TransferNeed(a.needs?.rest, b.needs?.rest, max);
        }
        internal static void TransferNeed(Need restA, Need restB, float max)
        {
            if (restA == null || restB == null || restA == restB) return;
            float amount = Mathf.Min(max, Mathf.Min(restA.CurLevel, restB.MaxLevel - restB.CurLevel));
            if (amount <= 0f) return;
            restA.CurLevel -= amount;
            restB.CurLevel += amount;
        }
        internal static void AverageNeeds(List<Need> needs)
        {
            if (needs.Count < 2) return;
            float average = needs.Average(n => n.CurLevelPercentage);
            foreach (var n in needs) n.CurLevelPercentage = average;
        }
        internal static void MoveNear(Pawn p, IntVec3 dest, Map map, float radius)
        {
            if (!p.Spawned || p.Map != map) return;
            if (p.Position == dest) return;
            foreach (var cell in GenRadial.RadialCellsAround(dest, radius, true))
            {
                if (!cell.InBounds(map) || !cell.Standable(map) || cell.GetFirstPawn(map) != null) continue;
                p.Position = cell;
                p.Notify_Teleported(true, true);
                return;
            }
        }
        internal static void Shift(Pawn p, IntVec3 center, Map map, bool inward, Pawn caster)
        {
            IntVec3 cell = GenRadial.RadialCellsAround(p.Position, 2f, false)
                .Where(c => c.InBounds(map) && c.Standable(map) && c.GetFirstPawn(map) == null
                    && (inward ? c.DistanceTo(center) < p.Position.DistanceTo(center) : c.DistanceTo(center) > p.Position.DistanceTo(center)))
                .OrderBy(c => inward ? c.DistanceTo(center) : -c.DistanceTo(center)).DefaultIfEmpty(IntVec3.Invalid).First();
            if (!cell.IsValid) return;
            p.Position = cell;
            p.Notify_Teleported(true, true);
        }
        internal static void Swap(Pawn a, Pawn b)
        {
            if (a.Map != b.Map || a == b) return;
            IntVec3 first = a.Position, second = b.Position;
            a.Position = second; b.Position = first;
            a.Notify_Teleported(false, true); b.Notify_Teleported(true, true);
        }
        internal static void MoveItem(Thing item, IntVec3 dest, Map map)
        {
            if (!item.Spawned || item.Map != map || item.def.category != ThingCategory.Item) return;
            IntVec3 origin = item.Position;
            item.DeSpawn();
            if (!GenPlace.TryPlaceThing(item, dest, map, ThingPlaceMode.Near))
                GenPlace.TryPlaceThing(item, origin, map, ThingPlaceMode.Near);
        }
    }
}
