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
    public class SpellEffect_ConcordanceCapstone : SpellEffect
    {
        public string mode;
        public float radius = 5f;

        public override void DrawPreview(SpellContext ctx, SpellAimInfo aim) =>
            ManaCastUtility.DrawArea(ctx, CellOf(aim), ctx.Size(radius));

        public override void Apply(SpellRun run, SpellMoment moment)
        {
            var map = run.map;
            var caster = run.caster;
            if (map == null || caster == null || !caster.Spawned) return;
            IntVec3 center = PosOf(run, moment).ToIntVec3();
            if (!center.InBounds(map)) return;
            float reach = Mathf.Clamp(run.Size(radius), 2f, 10f);
            var pawns = map.mapPawns.AllPawnsSpawned.Where(p => !p.Dead && p.Position.DistanceTo(center) <= reach).ToList();
            var allies = pawns.Where(p => p == caster || p.Faction != null && p.Faction == caster.Faction
                || caster.Faction == Faction.OfPlayer && p.IsPrisonerOfColony).ToList();
            var foes = pawns.Where(p => p.HostileTo(caster)).ToList();
            var things = GenRadial.RadialCellsAround(center, reach, true).Where(c => c.InBounds(map))
                .SelectMany(c => map.thingGrid.ThingsListAt(c)).Distinct().ToList();
            var buildings = things.OfType<Building>().Where(b => b.def.useHitPoints &&
                (b.Faction == null || b.Faction == caster.Faction)).ToList();
            var damaged = buildings.Where(b => b.HitPoints < b.MaxHitPoints)
                .OrderBy(b => b.HitPoints / (float)b.MaxHitPoints).ToList();
            var medicine = things.Where(t => t.Spawned && t.def == ThingDefOf.MedicineHerbal).ToList();
            var steel = things.Where(t => t.Spawned && t.def == ThingDefOf.Steel).ToList();
            var animals = allies.Where(p => p.RaceProps.Animal).ToList();
            var humans = allies.Where(p => p.RaceProps.Humanlike).ToList();

            switch (mode)
            {
                case "ToxinStill":
                    float removed = 0f;
                    foreach (var p in allies)
                    {
                        var h = p.health.hediffSet.hediffs.FirstOrDefault(x => x.def.defName == "ToxicBuildup");
                        if (h == null) continue;
                        removed += Mathf.Min(.15f, h.Severity);
                        SpellEffect_ConcordanceTechnique.ReduceHediff(p, "ToxicBuildup", .15f);
                    }
                    for (int i = 0; i < Mathf.Min(3, (int)((removed + .001f) / .3f)); i++)
                        GenPlace.TryPlaceThing(ThingMaker.MakeThing(ThingDefOf.MedicineHerbal), center, map, ThingPlaceMode.Near);
                    break;
                case "LastSalve":
                    foreach (var p in allies.Where(p => p.health.hediffSet.BleedRateTotal > 0f)
                        .OrderByDescending(p => p.health.hediffSet.BleedRateTotal).Take(4))
                    {
                        if (!Consume(medicine)) break;
                        SpellEffect_ConcordanceTechnique.HealWound(p, 7f, true);
                    }
                    break;
                case "EmptyExchange":
                    var enemies = foes.Where(p => !p.Downed).OrderBy(p => p.Position.DistanceTo(center)).Take(2).ToList();
                    if (enemies.Count == 2) SpellEffect_ConcordanceTechnique.Swap(enemies[0], enemies[1]);
                    break;
                case "ConstellationRecall":
                    ConcordanceDelayed.ReturnLater(map, caster, allies.Where(p => !p.Downed).Take(4), 480);
                    break;
                case "FortressCircuit":
                    EqualizeBuildings(buildings);
                    break;
                case "SalvageRepair":
                    foreach (var b in damaged.Take(3))
                    {
                        if (!Consume(steel)) break;
                        SpellEffect_ConcordanceTechnique.Repair(b, 40);
                    }
                    break;
                case "PackFormation":
                    var places = GenRadial.RadialCellsAround(center, Mathf.Min(6f, reach), true)
                        .Where(c => c.InBounds(map) && c.Standable(map) && c.GetFirstPawn(map) == null && c.DistanceTo(center) >= 2.5f).ToList();
                    for (int i = 0; i < Mathf.Min(animals.Count, places.Count); i++)
                        if (!animals[i].Downed) animals[i].jobs?.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, places[i]), JobTag.Misc);
                    break;
                case "HerdRescue":
                    foreach (var p in animals.Where(p => p.Downed).Take(3))
                    {
                        SpellEffect_ConcordanceTechnique.MoveNear(p, caster.Position, map, 2f);
                        SpellEffect_ConcordanceTechnique.HealWound(p, 6f, false);
                    }
                    break;
                case "SharedDiscipline":
                    var teacher = humans.Where(p => p.skills != null && !p.skills.GetSkill(SkillDefOf.Social).TotallyDisabled)
                        .OrderByDescending(p => p.skills.GetSkill(SkillDefOf.Social).Level).FirstOrDefault();
                    if (teacher != null)
                        foreach (var p in humans.Where(p => p != teacher && p.skills != null &&
                            !p.skills.GetSkill(SkillDefOf.Social).TotallyDisabled &&
                            p.skills.GetSkill(SkillDefOf.Social).Level + 2 < teacher.skills.GetSkill(SkillDefOf.Social).Level))
                            p.skills.Learn(SkillDefOf.Social, 160f, true);
                    break;
                case "LegacyLesson":
                    if (caster.skills != null)
                    {
                        var best = caster.skills.skills.Where(s => !s.TotallyDisabled).OrderByDescending(s => s.Level).FirstOrDefault();
                        if (best != null)
                            foreach (var p in humans.Where(p => p != caster && p.skills != null &&
                                !p.skills.GetSkill(best.def).TotallyDisabled && p.skills.GetSkill(best.def).Level + 3 <= best.Level))
                                p.skills.Learn(best.def, 180f, true);
                    }
                    break;
                case "BorrowedRest":
                    var tired = allies.Where(p => p.needs?.rest != null).OrderBy(p => p.needs.rest.CurLevelPercentage).FirstOrDefault();
                    if (tired != null)
                        foreach (var p in foes.Where(p => p.needs?.rest != null))
                            SpellEffect_ConcordanceTechnique.TransferNeed(p.needs.rest, tired.needs.rest, .04f);
                    break;
                case "LucidBargain":
                    foreach (var p in allies.Where(p => p.InMentalState).Take(3))
                    {
                        var joy = caster.needs?.joy;
                        if (joy == null || joy.CurLevel < .08f) break;
                        joy.CurLevel -= .08f;
                        SpellEffect_ConcordanceTechnique.Recover(p);
                    }
                    break;
                case "GravityTide": ConcordanceDelayed.Add(map, center, caster, "GravityTide", 180, reach); break;
                case "WeightlessRescue":
                    foreach (var p in allies.Where(p => p.Downed && p != caster).Take(3))
                        SpellEffect_ConcordanceTechnique.MoveNear(p, caster.Position, map, 2f);
                    foreach (var p in foes.Where(p => p.Position.DistanceTo(caster.Position) <= 3f))
                        SpellEffect_ConcordanceTechnique.Shift(p, caster.Position, map, false, caster);
                    break;
                case "LivingInk": ConcordanceDelayed.Add(map, center, caster, "RecordWounds", 360, reach); break;
                case "SealRestoration": ConcordanceDelayed.Add(map, center, caster, "InkMasonry", 360, reach); break;
                case "MetalExchange":
                    var items = things.Where(t => t.Spawned && t.def.category == ThingCategory.Item && Metal(t)).Take(2).ToList();
                    if (items.Count == 2)
                    {
                        var a = items[0].Position; var b = items[1].Position;
                        items[0].Position = b; items[1].Position = a;
                    }
                    break;
                case "MetalShelter":
                    foreach (var b in buildings.Where(Metal))
                    {
                        var fires = things.OfType<Fire>().Where(f => f.Spawned && f.Position.DistanceTo(b.Position) <= 1.5f).ToList();
                        if (fires.Count == 0) continue;
                        foreach (var f in fires) f.Destroy();
                        SpellEffect_ConcordanceTechnique.Repair(b, 25);
                    }
                    break;
                case "VeilEscape":
                    foreach (var p in foes.Where(p => p.CurJob?.targetA.Thing == caster))
                        p.jobs?.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, center), JobTag.Misc);
                    SpellEffect_ConcordanceTechnique.MoveNear(caster, center, map, 2f);
                    break;
                case "FalseExchange":
                    var pursuers = foes.Where(p => !p.Downed && p.CurJob?.targetA.Thing == caster).Take(2).ToList();
                    if (pursuers.Count == 2) SpellEffect_ConcordanceTechnique.Swap(pursuers[0], pursuers[1]);
                    break;
                case "MercyPact":
                    foreach (var p in allies.Where(p => p.Downed && p.health.hediffSet.BleedRateTotal > 0f).Take(3))
                    {
                        if (!Consume(medicine)) break;
                        SpellEffect_ConcordanceTechnique.HealWound(p, 8f, true);
                    }
                    break;
                case "CrownAccord":
                    if (humans.Count(p => p.IsFreeColonist) >= 2)
                        foreach (var p in humans.Where(p => p.IsPrisonerOfColony && p.guest != null))
                            p.guest.resistance = Mathf.Max(0f, p.guest.resistance - .6f);
                    break;
                case "QuietCordon":
                    var isolated = foes.Where(p => foes.All(q => q == p || q.Position.DistanceTo(p.Position) > 3f))
                        .OrderBy(p => p.Position.DistanceTo(center)).ToList();
                    foreach (var p in isolated) p.jobs?.StopAll(false);
                    if (isolated.Count > 0 && !isolated[0].Downed)
                        SpellEffect_ConcordanceTechnique.Shift(isolated[0], center, map, true, caster);
                    break;
                case "CustodyRelay":
                    foreach (var p in foes.Where(p => p.Downed).Take(3))
                        SpellEffect_ConcordanceTechnique.MoveNear(p, caster.Position, map, 3f);
                    break;
                case "VoidEject":
                    var edge = GenRadial.RadialCellsAround(center, Mathf.Min(10f, reach + 2f), true)
                        .Where(c => c.InBounds(map) && c.Standable(map) && c.DistanceTo(center) >= reach + 1f).ToList();
                    int e = 0;
                    foreach (var p in foes.Take(3))
                        if (edge.Count > 0) SpellEffect_ConcordanceTechnique.MoveNear(p, edge[e++ % edge.Count], map, 1.5f);
                    break;
                case "TwoWayGate":
                    var travellers = map.mapPawns.AllPawnsSpawned.Where(p => !p.Dead && !p.Downed &&
                        (p == caster || p.Faction != null && p.Faction == caster.Faction) &&
                        p.Position.DistanceTo(caster.Position) <= 4f).Take(3).ToList();
                    if (ConcordanceDelayed.ReturnLater(map, caster, travellers, 480))
                        foreach (var p in travellers) SpellEffect_ConcordanceTechnique.MoveNear(p, center, map, 3f);
                    break;
                case "TripwireChain":
                    foreach (var offset in new[] { -3, 0, 3 })
                    {
                        var c = center + new IntVec3(offset, 0, 0);
                        if (c.InBounds(map)) ConcordanceDelayed.Add(map, c, caster, "AlarmSeal", 1200, 2f);
                    }
                    break;
                case "ForgeSeal":
                    if (steel.Count > 0 && ConcordanceDelayed.Add(map, center, caster, "RepairSeal", 240, reach)) Consume(steel);
                    break;
                case "RefugeCircle":
                    var roof = GenRadial.RadialCellsAround(caster.Position, 5f, true)
                        .Where(c => c.InBounds(map) && c.Standable(map) && c.Roofed(map) && c.GetFirstPawn(map) == null).ToList();
                    foreach (var p in allies.Where(p => p.Downed).Take(3))
                        if (roof.Count > 0) { SpellEffect_ConcordanceTechnique.MoveNear(p, roof[0], map, .5f); roof.RemoveAt(0); }
                    break;
                case "ConsecratedTriage":
                    foreach (var p in allies.OrderByDescending(p => p.Position.Roofed(map))
                        .ThenBy(p => p.health.summaryHealth.SummaryHealthPercent).Take(3))
                        SpellEffect_ConcordanceTechnique.HealWound(p, 6f, false);
                    break;
                case "MistPurify":
                    foreach (var f in things.OfType<Filth>().Where(f => f.Spawned && f.def == ThingDefOf.Filth_Blood).Take(10))
                    {
                        var cell = f.Position;
                        f.Destroy();
                        foreach (var p in allies.Where(p => p.Position.DistanceTo(cell) <= 2f))
                            SpellEffect_ConcordanceTechnique.ReduceHediff(p, "Heatstroke", .03f);
                    }
                    break;
                case "ThermalBalance":
                    var hot = allies.Where(p => p.health.hediffSet.hediffs.Any(h => h.def.defName == "Heatstroke")).ToList();
                    var cold = allies.Where(p => p.health.hediffSet.hediffs.Any(h => h.def.defName == "Hypothermia")).ToList();
                    for (int i = 0; i < Mathf.Min(hot.Count, cold.Count); i++)
                    {
                        var hh = hot[i].health.hediffSet.hediffs.First(h => h.def.defName == "Heatstroke");
                        var ch = cold[i].health.hediffSet.hediffs.First(h => h.def.defName == "Hypothermia");
                        float amount = Mathf.Min(.15f, Mathf.Min(hh.Severity, ch.Severity));
                        SpellEffect_ConcordanceTechnique.ReduceHediff(hot[i], "Heatstroke", amount);
                        SpellEffect_ConcordanceTechnique.ReduceHediff(cold[i], "Hypothermia", amount);
                    }
                    break;
                case "LinkedReserves":
                    SpellEffect_ConcordanceTechnique.AverageNeeds(allies.Select(p => (Need)p.needs?.food).Where(n => n != null).ToList());
                    SpellEffect_ConcordanceTechnique.AverageNeeds(allies.Select(p => (Need)p.needs?.rest).Where(n => n != null).ToList());
                    break;
                case "ConduitLoan":
                    var recipient = allies.Where(p => p != caster && p.needs?.rest != null && p.needs?.joy != null)
                        .OrderBy(p => p.needs.rest.CurLevelPercentage + p.needs.joy.CurLevelPercentage).FirstOrDefault();
                    if (recipient != null)
                    {
                        SpellEffect_ConcordanceTechnique.TransferNeed(caster.needs?.rest, recipient.needs.rest, .12f);
                        SpellEffect_ConcordanceTechnique.TransferNeed(caster.needs?.joy, recipient.needs.joy, .12f);
                    }
                    break;
                case "GaleSweep":
                    foreach (var f in things.OfType<Filth>().Where(f => f.Spawned).Take(12)) f.Destroy();
                    foreach (var p in foes.OrderBy(p => p.Position.DistanceTo(center)).Take(3))
                        SpellEffect_ConcordanceTechnique.Shift(p, center, map, false, caster);
                    break;
                case "RainHarvest":
                    if (map.weatherManager.curWeather.rainRate > .2f)
                        foreach (var plant in things.OfType<Plant>().Where(p => p.sown && p.Growth < 1f).Take(5))
                            plant.Growth = Mathf.Min(1f, plant.Growth + .04f);
                    break;
            }
            string school = run.spell?.affinity;
            var variant = school == null ? null : DefDatabase<AffinityVariantDef>.GetNamedSilentFail(school);
            ConcordanceDelayed.Glyph(map, center, variant?.parent ?? school, mode);
        }

        private static bool Metal(Thing t) => t.def == ThingDefOf.Steel ||
            t.Stuff?.stuffProps?.categories?.Any(c => c.defName == "Metallic") == true;
        private static bool Consume(List<Thing> stacks)
        {
            var t = stacks.FirstOrDefault(x => x.Spawned && x.stackCount > 0);
            if (t == null) return false;
            if (t.stackCount == 1) t.Destroy(); else t.stackCount--;
            return true;
        }
        private static void EqualizeBuildings(List<Building> buildings)
        {
            if (buildings.Count < 2) return;
            long total = buildings.Sum(b => (long)b.HitPoints);
            long maximum = buildings.Sum(b => (long)b.MaxHitPoints);
            if (maximum <= 0) return;
            float fraction = (float)total / maximum;
            foreach (var b in buildings) b.HitPoints = Mathf.Clamp((int)(b.MaxHitPoints * fraction), 1, b.MaxHitPoints);
            long remaining = total - buildings.Sum(b => (long)b.HitPoints);
            foreach (var b in buildings)
            {
                int adjustment = (int)Math.Max(1L - b.HitPoints, Math.Min((long)b.MaxHitPoints - b.HitPoints, remaining));
                b.HitPoints += adjustment;
                remaining -= adjustment;
                if (remaining == 0) break;
            }
        }
    }
}
