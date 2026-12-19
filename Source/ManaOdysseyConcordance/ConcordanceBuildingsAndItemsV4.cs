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
    // === #8 Thunder Rod (Weather Lightning Harvester -> Power/Mana Crystal) ===
    public class CompProperties_WeatherLightningRod : CompProperties
    {
        public float ticksPerCharge = 60000f;
        public CompProperties_WeatherLightningRod() => compClass = typeof(CompWeatherLightningRod);
    }

    public class CompWeatherLightningRod : ThingComp
    {
        private CompProperties_WeatherLightningRod Props => (CompProperties_WeatherLightningRod)props;
        private float charge;
        public override void PostExposeData() => Scribe_Values.Look(ref charge, "charge", 0f);

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            float bonus = parent.Map.weatherManager.curWeather.rainRate > 0.2f ? 500f : 180f;
            charge += bonus;
            if (charge >= Props.ticksPerCharge)
            {
                charge = 0f;
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal), parent.Position, parent.Map, ThingPlaceMode.Near);
                Messages.Message("MOC_Msg_LightningCrystal".Translate(), parent, MessageTypeDefOf.PositiveEvent, false);
            }
        }
    }

    // === #8 Academy Classroom / #42 Boarding School XP aura ===
    public class CompProperties_AcademyClassroom : CompProperties
    {
        public float radius = 8f;
        public CompProperties_AcademyClassroom() => compClass = typeof(CompAcademyClassroom);
    }

    public class CompAcademyClassroom : ThingComp
    {
        private CompProperties_AcademyClassroom Props => (CompProperties_AcademyClassroom)props;

        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned)
            {
                if (p.Position.DistanceTo(parent.Position) > Props.radius) continue;
                p.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(18f, true);
            }
        }
    }

    // === #8 Dream Greenhouse (passive DreamCrystal + mood boost) ===
    public class CompProperties_DreamGreenhouse : CompProperties
    {
        public CompProperties_DreamGreenhouse() => compClass = typeof(CompDreamGreenhouse);
    }

    public class CompDreamGreenhouse : ThingComp
    {
        private int counter;
        public override void PostExposeData() => Scribe_Values.Look(ref counter, "counter", 0);
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            counter++;
            if (counter >= 280) // ~1.2 days
            {
                counter = 0;
                ThingDef dc = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_DreamCrystal") ?? ConcordanceDefOf.MO_ManaCrystal;
                GenPlace.TryPlaceThing(ThingMaker.MakeThing(dc), parent.Position, parent.Map, ThingPlaceMode.Near);
            }
        }
    }

    // === #49 Magic Recycler (dismantles spare items/ampoules into Mana Crystals) ===
    public class CompProperties_MagicRecycler : CompProperties
    {
        public CompProperties_MagicRecycler() => compClass = typeof(CompMagicRecycler);
    }

    public class CompMagicRecycler : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_RecycleMagic".Translate(),
                defaultDesc = "MOC_Gizmo_RecycleMagic_Desc".Translate(),
                icon = TexCommand.DesirePower,
                action = () =>
                {
                    if (parent.Map == null) return;
                    Thing found = parent.Map.listerThings.ThingsMatching(ThingRequest.ForGroup(ThingRequestGroup.Weapon))
                        .FirstOrDefault(w => w.Position.DistanceTo(parent.Position) <= 5f && w.def.IsWithinCategory(ThingCategoryDefOf.Weapons));
                    if (found == null) { Messages.Message("MOC_Msg_NeedWeaponNear".Translate(), parent, MessageTypeDefOf.RejectInput); return; }
                    found.Destroy();
                    GenPlace.TryPlaceThing(ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal), parent.Position, parent.Map, ThingPlaceMode.Near);
                }
            };
        }
    }

    // === #44 Library Book Copier (duplicates mana scrolls/manuals) ===
    public class CompProperties_BookCopier : CompProperties
    {
        public CompProperties_BookCopier() => compClass = typeof(CompBookCopier);
    }

    public class CompBookCopier : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_CopyScroll".Translate(),
                defaultDesc = "MOC_Gizmo_CopyScroll_Desc".Translate(),
                icon = TexCommand.Install,
                action = () =>
                {
                    if (parent.Map == null) return;
                    Thing crys = parent.Map.listerThings.ThingsOfDef(ConcordanceDefOf.MO_ManaCrystal).FirstOrDefault(t => t.stackCount >= 2);
                    ThingDef scroll = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_ManaScroll_Single");
                    if (crys == null || scroll == null) { Messages.Message("MOC_Msg_NeedCrystals2".Translate(), parent, MessageTypeDefOf.RejectInput); return; }
                    crys.SplitOff(2).Destroy();
                    GenPlace.TryPlaceThing(ThingMaker.MakeThing(scroll), parent.Position, parent.Map, ThingPlaceMode.Near);
                }
            };
        }
    }

    // === #53 Quarantine Gate (strips toxins & exposes double agents!) ===
    public class CompProperties_QuarantineGate : CompProperties
    {
        public float radius = 4f;
        public CompProperties_QuarantineGate() => compClass = typeof(CompQuarantineGate);
    }

    public class CompQuarantineGate : ThingComp
    {
        private CompProperties_QuarantineGate Props => (CompProperties_QuarantineGate)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(parent.Position) <= Props.radius))
            {
                Hediff tox = p.health.hediffSet.GetFirstHediffOfDef(HediffDefOf.ToxicBuildup);
                if (tox != null) tox.Severity = Mathf.Max(0f, tox.Severity - 0.12f);
                if (GameComponent_ConcordanceV4.Self?.doubleAgents.Contains(p.thingIDNumber) == true)
                {
                    GameComponent_ConcordanceV4.Self.doubleAgents.Remove(p.thingIDNumber);
                    Messages.Message("MOC_Msg_AgentExposed".Translate(p.LabelShortCap), p, MessageTypeDefOf.ThreatBig, true);
                }
            }
        }
    }

    // === #93 True-Sight Lantern (reveals invisible Mirage & detects nearby sappers) ===
    public class CompProperties_TrueSightLantern : CompProperties
    {
        public float radius = 12f;
        public CompProperties_TrueSightLantern() => compClass = typeof(CompTrueSightLantern);
    }

    public class CompTrueSightLantern : ThingComp
    {
        private CompProperties_TrueSightLantern Props => (CompProperties_TrueSightLantern)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            foreach (Pawn p in parent.Map.mapPawns.AllPawnsSpawned.Where(x => x.HostileTo(Faction.OfPlayer) && x.Position.DistanceTo(parent.Position) <= Props.radius))
            {
                HediffDef invDef = DefDatabase<HediffDef>.GetNamedSilentFail("PsychicInvisibility");
                Hediff inv = invDef != null ? p.health.hediffSet.GetFirstHediffOfDef(invDef) : null;
                if (inv != null) p.health.RemoveHediff(inv);
            }
        }
    }

    // === #97 Training Dummy (safe combat + magic XP sparring) ===
    public class CompProperties_TrainingDummy : CompProperties
    {
        public float radius = 5f;
        public CompProperties_TrainingDummy() => compClass = typeof(CompTrainingDummy);
    }

    public class CompTrainingDummy : ThingComp
    {
        private CompProperties_TrainingDummy Props => (CompProperties_TrainingDummy)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned.Where(x => !x.Drafted && x.Position.DistanceTo(parent.Position) <= Props.radius))
            {
                p.skills?.GetSkill(SkillDefOf.Melee)?.Learn(14f, true);
                p.skills?.GetSkill(SkillDefOf.Shooting)?.Learn(14f, true);
            }
        }
    }

    // === #81 Sleeper Rune Mine (triggers EMP/Stun when 2+ foes cross!) ===
    public class CompProperties_SleeperRuneMine : CompProperties
    {
        public float radius = 4f;
        public CompProperties_SleeperRuneMine() => compClass = typeof(CompSleeperRuneMine);
    }

    public class CompSleeperRuneMine : ThingComp
    {
        private CompProperties_SleeperRuneMine Props => (CompProperties_SleeperRuneMine)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            var foes = parent.Map.mapPawns.AllPawnsSpawned.Where(x => !x.Dead && x.HostileTo(Faction.OfPlayer) && x.Position.DistanceTo(parent.Position) <= Props.radius).ToList();
            if (foes.Count < 2) return;
            GenExplosion.DoExplosion(parent.Position, parent.Map, Props.radius, DamageDefOf.Stun, parent, 20);
            parent.Destroy();
        }
    }

    // === #35 Inter-Settlement Portal Beacon (teleports pawn safely to edge/drop spot) ===
    public class CompProperties_PortalBeacon : CompProperties
    {
        public CompProperties_PortalBeacon() => compClass = typeof(CompPortalBeacon);
    }

    public class CompPortalBeacon : ThingComp
    {
        public override IEnumerable<Gizmo> CompGetGizmosExtra()
        {
            yield return new Command_Action
            {
                defaultLabel = "MOC_Gizmo_PortalRally".Translate(),
                defaultDesc = "MOC_Gizmo_PortalRally_Desc".Translate(),
                icon = TexCommand.GatherSpotActive,
                action = () =>
                {
                    if (parent.Map == null) return;
                    foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Downed))
                        p.Position = CellFinder.RandomClosewalkCellNear(parent.Position, parent.Map, 3);
                }
            };
        }
    }

    // === #12 Odyssey Astral Helm / Anomaly Ward Cell / #8 Oath Altar / #70 Memorial Stele ===
    public class CompProperties_ConcordanceAuraBuilding : CompProperties
    {
        public string hediffDefName = "MOC_SerenityAura";
        public float radius = 10f;
        public float manaPulse = 0f;
        public bool cleanseCorruption = false;
        public CompProperties_ConcordanceAuraBuilding() => compClass = typeof(CompConcordanceAuraBuilding);
    }

    public class CompConcordanceAuraBuilding : ThingComp
    {
        private CompProperties_ConcordanceAuraBuilding Props => (CompProperties_ConcordanceAuraBuilding)props;
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            if (Props.cleanseCorruption)
                GameComponent_ConcordanceV4.Self?.CleanseCorruption(parent.Map, parent.Position, Props.radius);

            HediffDef hd = DefDatabase<HediffDef>.GetNamedSilentFail(Props.hediffDefName);
            foreach (Pawn p in parent.Map.mapPawns.FreeColonistsSpawned.Where(x => x.Position.DistanceTo(parent.Position) <= Props.radius))
            {
                if (hd != null && !p.health.hediffSet.HasHediff(hd))
                    AwakeningAndControlUtil.AddTimedHediff(p, hd, 40f, 1f);
                if (Props.manaPulse > 0f)
                {
                    CompManaCast mc = p.TryGetComp<CompManaCast>();
                    if (mc != null) mc.SetMana(Mathf.Min(mc.MaxMana, mc.Mana + Props.manaPulse));
                }
            }
        }
    }

    // === #19 Single-Use Spell Scroll / #26 Forbidden Tome / #4 Fake License / #9 Gadgets ===
    public class CompProperties_V4ConsumableEffect : CompProperties_UseEffect
    {
        public string mode = "SpellScroll"; // SpellScroll | ForbiddenTome | FakeLicense | SmokeTar | SleepDust | FieldCoagulant
        public CompProperties_V4ConsumableEffect() => compClass = typeof(CompUseEffect_V4Consumable);
    }

    public class CompUseEffect_V4Consumable : CompUseEffect
    {
        private CompProperties_V4ConsumableEffect Props => (CompProperties_V4ConsumableEffect)props;

        public override void DoEffect(Pawn user)
        {
            if (user == null) return;
            switch (Props.mode)
            {
                case "SpellScroll":
                    AwakeningAndControlUtil.GrantBonusSpellPoints(user, 1);
                    CompManaCast mc = user.TryGetComp<CompManaCast>();
                    if (mc != null) mc.SetMana(mc.MaxMana);
                    break;
                case "ForbiddenTome":
                    AwakeningAndControlUtil.IllegalAwaken(user, 3, 1.1f, 0.35f, true, false, ConcordanceAffinities.All[Rand.Range(0, ConcordanceAffinities.All.Length)].Key, null, 0.6f, "tome");
                    GameComponent_ConcordanceV4.Self?.SetCurse(user, "Sleepless");
                    GameComponent_ConcordanceV4.Self?.AddCorruption(user.Map, user.Position, 12f);
                    break;
                case "FakeLicense":
                    AwakeningAndControlUtil.AddTimedHediff(user, ConcordanceDefOf.MOC_LicensedMage, 600f, 1f);
                    AwakeningAndControlUtil.ReduceCouncilHeat(0.55f, "Fake license");
                    break;
                case "SmokeTar":
                    if (user.Map != null) GasUtility.AddGas(user.Position, user.Map, GasType.BlindSmoke, 3.5f);
                    break;
                case "SleepDust":
                    if (user.Map != null)
                        foreach (Pawn foe in user.Map.mapPawns.AllPawnsSpawned.Where(x => x.HostileTo(Faction.OfPlayer) && x.Position.DistanceTo(user.Position) <= 6f))
                            AwakeningAndControlUtil.AddTimedHediff(foe, ConcordanceDefOf.MOC_Sedated, 35f, 0.7f);
                    break;
                case "FieldCoagulant":
                    HediffDef coag = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_Coagulant");
                    if (coag != null) AwakeningAndControlUtil.AddTimedHediff(user, coag, 120f, 1f);
                    break;
            }
        }
    }

    // === #4 Hide Stash (reduces Council inspection discovery!) ===
    public class CompProperties_HiddenStash : CompProperties
    {
        public CompProperties_HiddenStash() => compClass = typeof(CompHiddenStash);
    }

    public class CompHiddenStash : ThingComp
    {
        public override void CompTickRare()
        {
            if (parent.Map == null) return;
            if (Rand.Chance(0.05f) && (GameComponent_Notoriety.Self?.Stars ?? 0f) > 0.25f)
                AwakeningAndControlUtil.ReduceCouncilHeat(0.02f, null);
        }
    }
}
