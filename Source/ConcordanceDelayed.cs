using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    public class ConcordanceDelayed : GameComponent
    {
        private List<DelayedSeal> seals = new List<DelayedSeal>();
        private static ConcordanceDelayed Instance => Current.Game?.GetComponent<ConcordanceDelayed>();

        public ConcordanceDelayed(Game game) { }

        public static void Glyph(Map map, IntVec3 center, string school, string mode)
        {
            ConcordanceGlyphs.Draw(map, center, school, mode, 0);
            var component = Instance;
            if (component == null || component.seals.Count(s => s.kind == "Glyph") >= 64) return;
            int now = Find.TickManager.TicksGame;
            component.seals.Add(new DelayedSeal
            {
                map = map, center = center, kind = "Glyph", school = school, mode = mode,
                phase = 1, nextPulse = now + 8, due = now + 32
            });
        }

        public static bool ReturnLater(Map map, Pawn caster, IEnumerable<Pawn> pawns, int delay)
        {
            var component = Instance;
            if (component == null || component.seals.Count(s => s.kind != "Glyph") >= 128) return false;
            var seal = new DelayedSeal { map = map, caster = caster, kind = "ReturnPositions",
                due = Find.TickManager.TicksGame + delay };
            foreach (var p in pawns)
                seal.positions.Add(new PositionRecord { pawn = p, cell = p.Position });
            if (seal.positions.Count == 0) return false;
            component.seals.Add(seal);
            return true;
        }

        public static bool Add(Map map, IntVec3 center, Pawn caster, string kind, int delay, float radius)
        {
            var component = Instance;
            if (component == null || component.seals.Count(s => s.kind != "Glyph") >= 128) return false;
            var seal = new DelayedSeal
            {
                map = map, center = center, caster = caster, kind = kind,
                radius = radius, due = Find.TickManager.TicksGame + delay,
                nextPulse = Find.TickManager.TicksGame + 30
            };
            if (kind.StartsWith("Ink"))
            {
                foreach (var p in map.mapPawns.AllPawnsSpawned.Where(p => p.Position.DistanceTo(center) <= radius))
                    seal.initial.Add(p);
                foreach (var cell in GenRadial.RadialCellsAround(center, radius, true))
                {
                    if (!cell.InBounds(map)) continue;
                    foreach (var b in map.thingGrid.ThingsListAt(cell).OfType<Building>().Where(b => b.def.useHitPoints))
                        if (!seal.initial.Contains(b)) { seal.initial.Add(b); seal.hp.Add(b.HitPoints); }
                }
            }
            if (kind == "LucidWake" || kind == "RecordWounds")
            {
                foreach (var p in map.mapPawns.AllPawnsSpawned.Where(p => p.Position.DistanceTo(center) <= radius))
                {
                    if (kind == "LucidWake" && p.InMentalState) seal.initial.Add(p);
                    if (kind == "RecordWounds")
                        seal.records.Add(new WoundRecord { pawn = p, severity = InjuryTotal(p) });
                }
            }
            component.seals.Add(seal);
            return true;
        }

        internal static float InjuryTotal(Pawn p) =>
            p.health.hediffSet.hediffs.OfType<Hediff_Injury>().Sum(h => h.Severity);

        public override void GameComponentTick()
        {
            int now = Find.TickManager.TicksGame;
            for (int i = seals.Count - 1; i >= 0; i--)
            {
                var active = seals[i];
                if (active.kind == "Glyph")
                {
                    if (active.map == null || !Find.Maps.Contains(active.map) || now >= active.due)
                        seals.RemoveAt(i);
                    else if (now >= active.nextPulse)
                    {
                        ConcordanceGlyphs.Draw(active.map, active.center, active.school, active.mode, active.phase++);
                        active.nextPulse = now + 8;
                    }
                    continue;
                }
                if (active.map != null && Find.Maps.Contains(active.map) && now >= active.nextPulse && now < active.due)
                {
                    active.nextPulse = now + 30;
                    if (active.kind == "AlarmSeal" && active.HasFoe())
                    {
                        seals.RemoveAt(i);
                        active.Trigger();
                        continue;
                    }
                    if (active.kind == "GravityWell") active.Pull();
                    if (active.kind == "GravityTide") active.Tide();
                }
                if (seals[i].due > now) continue;
                var seal = seals[i];
                seals.RemoveAt(i);
                if (seal.map != null && Find.Maps.Contains(seal.map) && seal.kind != "AlarmSeal") seal.Trigger();
            }
        }

        public override void ExposeData()
        {
            Scribe_Collections.Look(ref seals, "concordanceSeals", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit && seals == null) seals = new List<DelayedSeal>();
        }
    }

    public class DelayedSeal : IExposable
    {
        public Map map;
        public IntVec3 center;
        public Pawn caster;
        public string kind;
        public float radius;
        public int due;
        public int nextPulse;
        public string school;
        public string mode;
        public int phase;
        public List<Thing> initial = new List<Thing>();
        public List<int> hp = new List<int>();
        public List<WoundRecord> records = new List<WoundRecord>();
        public List<PositionRecord> positions = new List<PositionRecord>();

        public void ExposeData()
        {
            Scribe_References.Look(ref map, "map");
            Scribe_References.Look(ref caster, "caster");
            Scribe_Values.Look(ref center, "center");
            Scribe_Values.Look(ref kind, "kind");
            Scribe_Values.Look(ref radius, "radius");
            Scribe_Values.Look(ref due, "due");
            Scribe_Values.Look(ref nextPulse, "nextPulse");
            Scribe_Values.Look(ref school, "school");
            Scribe_Values.Look(ref mode, "mode");
            Scribe_Values.Look(ref phase, "phase");
            Scribe_Collections.Look(ref initial, "initial", LookMode.Reference);
            Scribe_Collections.Look(ref hp, "hp", LookMode.Value);
            Scribe_Collections.Look(ref records, "records", LookMode.Deep);
            Scribe_Collections.Look(ref positions, "positions", LookMode.Deep);
            if (Scribe.mode == LoadSaveMode.PostLoadInit)
            {
                if (initial == null) initial = new List<Thing>();
                if (hp == null) hp = new List<int>();
                if (records == null) records = new List<WoundRecord>();
                if (positions == null) positions = new List<PositionRecord>();
            }
        }

        public bool HasFoe() => caster != null && map.mapPawns.AllPawnsSpawned
            .Any(p => !p.Dead && p.HostileTo(caster) && p.Position.DistanceTo(center) <= radius);

        public void Pull()
        {
            if (caster == null) return;
            foreach (var p in map.mapPawns.AllPawnsSpawned
                .Where(p => !p.Dead && p.HostileTo(caster) && p.Position.DistanceTo(center) <= radius).ToList())
                SpellEffect_ConcordanceTechnique.Shift(p, center, map, true, caster);
        }

        public void Tide()
        {
            if (caster == null) return;
            bool inward = phase++ % 2 == 0;
            foreach (var p in map.mapPawns.AllPawnsSpawned
                .Where(p => !p.Dead && p.HostileTo(caster) && p.Position.DistanceTo(center) <= radius).ToList())
                SpellEffect_ConcordanceTechnique.Shift(p, center, map, inward, caster);
        }

        public void Trigger()
        {
            var pawns = map.mapPawns.AllPawnsSpawned
                .Where(p => !p.Dead && p.Position.DistanceTo(center) <= radius).ToList();
            bool Friend(Pawn p) => caster != null && (p == caster || p.Faction != null && p.Faction == caster.Faction);
            bool Foe(Pawn p) => caster != null && p.HostileTo(caster);
            if (kind == "ReturnPositions")
                foreach (var record in positions)
                    if (record.pawn != null && record.pawn.Spawned && record.pawn.Map == map)
                        SpellEffect_ConcordanceTechnique.MoveNear(record.pawn, record.cell, map, 2f);
            if (kind == "AstralBeacon" && caster != null && caster.Spawned && caster.Map == map)
                SpellEffect_ConcordanceTechnique.MoveNear(caster, center, map, 1.5f);
            if (kind == "GravityWell")
            {
                Pull();
                foreach (var p in pawns.Where(p => Foe(p) && p.Position.DistanceTo(center) <= 2f))
                    SpellEffect_ConcordanceTechnique.Stun(p, caster, 90);
            }
            if (kind == "LucidWake")
                foreach (var p in pawns.Where(p => Friend(p) && initial.Contains(p) && p.InMentalState))
                    SpellEffect_ConcordanceTechnique.Recover(p);
            if (kind == "RecordWounds")
                foreach (var record in records)
                {
                    var p = record.pawn;
                    if (p == null || !p.Spawned || p.Map != map || !Friend(p) || p.Position.DistanceTo(center) > radius) continue;
                    float budget = Mathf.Min(8f, ConcordanceDelayed.InjuryTotal(p) - record.severity);
                    foreach (var injury in p.health.hediffSet.hediffs.OfType<Hediff_Injury>().OrderByDescending(h => h.ageTicks).ToList())
                    {
                        if (budget <= 0f) break;
                        float amount = Mathf.Min(budget, injury.Severity);
                        injury.Heal(amount);
                        budget -= amount;
                    }
                }
            if (kind == "AlarmSeal" || kind == "InkAlarm")
                foreach (var p in pawns.Where(p => Foe(p) && (kind != "InkAlarm" || !initial.Contains(p))))
                    SpellEffect_ConcordanceTechnique.Stun(p, caster, 180);
            if (kind == "MercySeal" || kind == "InkRestoration")
                foreach (var p in pawns.Where(p => Friend(p) && (kind != "InkRestoration" || initial.Contains(p))))
                    SpellEffect_ConcordanceTechnique.HealWound(p, 5f, false);
            if (kind == "RepairSeal")
            {
                var repaired = new HashSet<Building>();
                foreach (var c in GenRadial.RadialCellsAround(center, radius, true))
                    if (c.InBounds(map))
                        foreach (var b in map.thingGrid.ThingsListAt(c).OfType<Building>().Where(b => b.def.useHitPoints))
                            if (repaired.Add(b)) SpellEffect_ConcordanceTechnique.Repair(b, 35);
            }
            if (kind == "InkMasonry")
            {
                int index = 0;
                foreach (var b in initial.OfType<Building>())
                {
                    if (index >= hp.Count) break;
                    int old = hp[index++];
                    if (b != null && b.Spawned && b.Map == map && b.Position.DistanceTo(center) <= radius)
                        b.HitPoints = Mathf.Min(b.MaxHitPoints, Mathf.Max(b.HitPoints, old));
                }
            }
            if (center.InBounds(map)) FleckMaker.ThrowLightningGlow(center.ToVector3Shifted(), map, 2f);
        }
    }

    public class WoundRecord : IExposable
    {
        public Pawn pawn;
        public float severity;
        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref severity, "severity");
        }
    }

    public class PositionRecord : IExposable
    {
        public Pawn pawn;
        public IntVec3 cell;
        public void ExposeData()
        {
            Scribe_References.Look(ref pawn, "pawn");
            Scribe_Values.Look(ref cell, "cell");
        }
    }
}
