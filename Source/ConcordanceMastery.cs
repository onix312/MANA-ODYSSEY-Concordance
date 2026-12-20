using System.Collections.Generic;
using System.Linq;
using ManaOdyssey;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    public partial class SpellEffect_ConcordanceTechnique
    {
        // Rank III adds a rule to each technique. The ordinary rank scaling
        // still belongs to Mana Odyssey. Cast state is kept out of this object.
        private void ApplyMastery(SpellRun run, IntVec3 center, List<Pawn> pawns,
            List<Pawn> friends, List<Pawn> foes, List<Pawn> humans, List<Pawn> animals,
            List<Thing> things, List<Building> buildings)
        {
            var map = run.map;
            var caster = run.caster;
            switch (technique)
            {
                case "Isolated":
                    foreach (var p in foes.Where(p => foes.All(q => q == p || q.Position.DistanceTo(p.Position) > 3f)))
                        p.jobs?.StopAll(false);
                    break;
                case "Crossfire":
                    foreach (var p in foes.Where(p => humans.Count(q => q.Position.DistanceTo(p.Position) <= 4f) >= 2).Take(1))
                        MoveNear(p, center, map, 1.5f);
                    break;
                case "Custody":
                    foreach (var p in humans.Where(p => p.IsPrisonerOfColony && p.guest != null && !p.InMentalState))
                        p.guest.resistance = Mathf.Max(0f, p.guest.resistance - 0.25f);
                    break;
                case "Masonry":
                    foreach (var f in things.OfType<Fire>().Where(f => f.Spawned && buildings.Any(b => b.Position.DistanceTo(f.Position) <= 1.5f)).Take(3))
                        f.Destroy();
                    break;
                case "LoadShare":
                    if (buildings.Count >= 2)
                    {
                        var weak = buildings.OrderBy(b => b.HitPoints / (float)b.MaxHitPoints).First();
                        var donor = buildings.OrderByDescending(b => b.HitPoints / (float)b.MaxHitPoints).First();
                        int amount = Mathf.Min(20, Mathf.Min(donor.HitPoints - 1, weak.MaxHitPoints - weak.HitPoints));
                        if (weak != donor && amount > 0) { donor.HitPoints -= amount; weak.HitPoints += amount; }
                    }
                    break;
                case "Firebreak":
                    if (things.OfType<Fire>().Any())
                        foreach (var b in buildings.OrderBy(b => b.HitPoints / (float)b.MaxHitPoints).Take(1)) Repair(b, 15);
                    break;
                case "Detox":
                    foreach (var p in friends.Where(p => p.health.hediffSet.hediffs.Any(h => h.def.defName == "ToxicBuildup")))
                        HealWound(p, 2f, false);
                    break;
                case "Coagulate":
                    foreach (var p in friends.Where(p => p.Downed && p != caster).Take(1))
                        MoveNear(p, caster.Position, map, 2f);
                    break;
                case "Distill":
                    var remaining = things.OfType<Filth>().Where(f => f.Spawned).Take(5).ToList();
                    if (remaining.Count == 5 && GenPlace.TryPlaceThing(ThingMaker.MakeThing(ThingDefOf.MedicineHerbal), center, map, ThingPlaceMode.Near))
                        foreach (var f in remaining) f.Destroy();
                    break;
                case "AstralOrbit":
                    var two = friends.Where(p => !p.Downed).Take(2).ToList();
                    if (two.Count == 2 && friends.Count(p => !p.Downed) == 2) Swap(two[0], two[1]);
                    break;
                case "AstralPair":
                    foreach (var p in humans.Where(p => p != caster && p.InMentalState).Take(1)) Recover(p);
                    break;
                case "AstralBeacon":
                    foreach (var p in friends.Where(p => p != caster && !p.Downed)
                        .OrderByDescending(p => p.Position.DistanceTo(caster.Position)).Take(1))
                        MoveNear(p, caster.Position, map, 2f);
                    break;
                case "TameFrenzy":
                    foreach (var p in animals.Where(p => !p.InMentalState && p.needs?.rest != null))
                        TransferNeed(caster.needs?.rest, p.needs.rest, 0.03f);
                    break;
                case "WildMend":
                    foreach (var p in animals.Where(p => p.Downed).Take(1)) MoveNear(p, caster.Position, map, 2f);
                    break;
                case "HerdCall":
                    foreach (var p in animals.Where(p => p.Position.DistanceTo(center) <= 2f))
                        TransferNeed(caster.needs?.rest, p.needs?.rest, 0.03f);
                    break;
                case "RecordWounds":
                    foreach (var b in buildings.OrderBy(b => b.HitPoints / (float)b.MaxHitPoints).Take(1)) Repair(b, 12);
                    break;
                case "Mentor":
                    foreach (var p in humans.Where(p => p.skills != null && p.skills.skills.Any(s => s.Level == 20)))
                        TransferNeed(caster.needs?.rest, p.needs?.rest, 0.04f);
                    break;
                case "StudyCircle":
                    foreach (var p in humans.Where(p => p.skills != null))
                    {
                        var mental = p.skills.GetSkill(SkillDefOf.Intellectual);
                        if (!mental.TotallyDisabled && mental.Level < 20) p.skills.Learn(SkillDefOf.Intellectual, 30f, true);
                    }
                    break;
                case "DreamCatch":
                    foreach (var p in foes.Where(p => p.needs?.rest != null && p.needs.rest.CurLevelPercentage < 0.35f))
                        p.jobs?.StopAll(false);
                    break;
                case "SleepDebt":
                    if (caster.needs?.rest != null && caster.needs.rest.CurLevelPercentage < 0.2f)
                        foreach (var p in foes.Where(p => p.needs?.rest != null))
                            TransferNeed(p.needs.rest, caster.needs.rest, 0.02f);
                    break;
                case "LucidWake":
                    foreach (var p in friends.Where(p => p.InMentalState))
                        TransferNeed(caster.needs?.joy, p.needs?.joy, 0.04f);
                    break;
                case "GravityWell":
                    foreach (var item in things.Where(t => t.Spawned && t.def.category == ThingCategory.Item).Take(2))
                        MoveItem(item, center, map);
                    break;
                case "Repulsion":
                    foreach (var p in foes.Where(p => p.Position.DistanceTo(center) <= 2f).Take(1)) p.jobs?.StopAll(false);
                    break;
                case "Horizon":
                    foreach (var p in friends.Where(p => p != caster && p.Downed).Take(1))
                        Shift(p, center, map, true, caster);
                    break;
                case "InkRestoration":
                    foreach (var p in friends.Where(p => p.Downed)) HealWound(p, 2f, true);
                    break;
                case "InkMasonry":
                    foreach (var f in things.OfType<Filth>().Where(f => f.Spawned).Take(4)) f.Destroy();
                    break;
                case "InkAlarm":
                    foreach (var p in foes.Where(p => p.CurJob?.targetA.Thing == caster)) p.jobs?.StopAll(false);
                    break;
                case "MetalGather":
                    foreach (var b in buildings.Where(b => b.Stuff != null).Take(1)) Repair(b, 15);
                    break;
                case "MetalRepair":
                    foreach (var f in things.OfType<Fire>().Where(f => f.Spawned && buildings.Any(b => b.Position.DistanceTo(f.Position) <= 1.5f)).Take(2))
                        f.Destroy();
                    break;
                case "MagneticDisarm":
                    foreach (var p in foes.Where(p => p.Position.DistanceTo(center) <= 2f && p.equipment?.Primary == null))
                        Shift(p, center, map, false, caster);
                    break;
                case "BreakPursuit":
                    foreach (var p in friends.Where(p => p != caster && p.CurJob?.targetA.Thing == caster).Take(1))
                        p.jobs?.StopAll(false);
                    break;
                case "Exchange":
                    foreach (var p in humans.Where(p => p != caster && !p.Downed).OrderBy(p => p.Position.DistanceTo(caster.Position)).Take(1))
                        TransferNeed(caster.needs?.rest, p.needs?.rest, 0.04f);
                    break;
                case "FalseTrail":
                    foreach (var p in foes.Where(p => p.CurJob?.targetA.Thing == caster))
                        p.jobs?.StopAll(false);
                    break;
                case "OathSanctuary":
                    foreach (var p in humans.Where(p => p.Downed && p != caster).Take(1)) MoveNear(p, caster.Position, map, 2f);
                    break;
                case "Reconcile":
                    foreach (var p in humans.Where(p => !p.InMentalState && p != caster))
                        TransferNeed(caster.needs?.joy, p.needs?.joy, 0.02f);
                    break;
                case "PrisonerMercy":
                    if (humans.Count(p => p.IsFreeColonist) >= 2)
                        foreach (var p in humans.Where(p => p.IsPrisonerOfColony && p.InMentalState)) Recover(p);
                    break;
                case "ReturnGate":
                    foreach (var f in things.OfType<Fire>().Where(f => f.Spawned && f.Position.DistanceTo(caster.Position) <= 1.5f).Take(2)) f.Destroy();
                    break;
                case "Extraction":
                    foreach (var p in friends.Where(p => p.Downed)) HealWound(p, 2f, true);
                    break;
                case "GateLanding":
                    foreach (var p in friends.Where(p => p != caster && p.InMentalState)) Recover(p);
                    break;
                case "AlarmSeal":
                    foreach (var p in foes.Where(p => p.CurJob?.targetA.Thing == caster)) p.jobs?.StopAll(false);
                    break;
                case "RepairSeal":
                    foreach (var f in things.OfType<Filth>().Where(f => f.Spawned).Take(4)) f.Destroy();
                    break;
                case "MercySeal":
                    foreach (var p in friends.Where(p => p.Downed)) HealWound(p, 2f, true);
                    break;
                case "SanctuaryShelter":
                    foreach (var p in friends.Where(p => p.Downed)) ReduceHediff(p, "Hypothermia", 0.05f);
                    break;
                case "SanctuaryClear":
                    foreach (var p in friends.Where(p => p.Position.Roofed(map))) HealWound(p, 1f, true);
                    break;
                case "SanctuaryMend":
                    foreach (var p in friends.Where(p => p.Downed)) ReduceHediff(p, "Heatstroke", 0.05f);
                    break;
                case "SteamWash":
                    foreach (var p in friends.Where(p => p.Position.DistanceTo(center) <= 2f)) ReduceHediff(p, "Heatstroke", 0.05f);
                    break;
                case "SteamVent":
                    foreach (var p in friends.Where(p => p.IsBurning())) ReduceHediff(p, "Heatstroke", 0.1f);
                    break;
                case "SteamQuench":
                    foreach (var f in things.OfType<Fire>().Where(f => f.Spawned).Take(1)) f.Destroy();
                    break;
                case "RestRelay":
                    foreach (var p in friends.Where(p => p.needs?.rest != null && p.needs.rest.CurLevelPercentage < 0.3f && p != caster).Take(1))
                        TransferNeed(caster.needs?.rest, p.needs.rest, 0.04f);
                    break;
                case "FoodRelay":
                    foreach (var p in friends.Where(p => p.needs?.food != null && p.needs.food.CurLevelPercentage < 0.3f))
                        TransferNeed(caster.needs?.rest, p.needs?.rest, 0.02f);
                    break;
                case "JoyRelay":
                    foreach (var p in friends.Where(p => p.InMentalState && p.needs?.joy != null && p.needs.joy.CurLevelPercentage > 0.5f)) Recover(p);
                    break;
                case "GustClear":
                    foreach (var f in things.OfType<Fire>().Where(f => f.Spawned).Take(2)) f.Destroy();
                    break;
                case "StormShelter":
                    foreach (var p in friends.Where(p => p.Position.Roofed(map))) ReduceHediff(p, "Hypothermia", 0.05f);
                    break;
                case "Rainbreak":
                    foreach (var f in things.OfType<Fire>().Where(f => f.Spawned).Take(4)) f.Destroy();
                    break;
            }
        }
    }
}
