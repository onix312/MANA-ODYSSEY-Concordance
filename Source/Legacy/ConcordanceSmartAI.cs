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
    /// <summary>
    /// Concordance V4 Autonomous Pawn Intelligence — Magic + Everyday Survival + Combat.
    /// Makes colonists, allies, and enemy mages dramatically smarter and more self-reliant:
    ///   - MAGIC AI: honors presets (Balanced / Combat / Peaceful), respects CaptureMark & VowOfMercy,
    ///     avoids Core Burnout (#16), auto-extinguishes fires, clears toxic gas, heals/stops bleeding,
    ///     calms manhunters, disarms shooters, shields threatened allies, and counters hostile spells (#77).
    ///   - GENERAL AI: tactical retreat at low HP/heavy pain, auto-move out of gas/fire/corruption,
    ///     auto-beat adjacent fires, self-tend when hurt & safe, rescue downed allies & escort surrendering
    ///     prisoners, smart rest/food interruption before breakdown, and night watch patrol (#40).
    /// Uses 100% native AManaOdyssey cast calls (ManaCastUtility.CanCast + CompManaCast.Request).
    /// </summary>
    public class MapComponent_ConcordanceAI : MapComponent
    {
        private int tickCounter;
        private readonly Dictionary<int, int> lastThinkTick = new Dictionary<int, int>();

        public MapComponent_ConcordanceAI(Map map) : base(map) { }

        public override void MapComponentTick()
        {
            tickCounter++;
            if (tickCounter % 60 != 0) return; // check once per second, staggered per pawn
            if (map == null) return;

            bool magicOn = ConcordanceMod.Settings?.enableSmartMagicAI ?? true;
            bool generalOn = ConcordanceMod.Settings?.enableSmartGeneralAI ?? true;
            if (!magicOn && !generalOn) return;

            int now = Find.TickManager.TicksGame;
            var pawns = map.mapPawns.FreeColonistsSpawned;
            for (int i = 0; i < pawns.Count; i++)
            {
                Pawn p = pawns[i];
                if (p == null || p.Dead || p.Downed || p.InMentalState) continue;
                if (lastThinkTick.TryGetValue(p.thingIDNumber, out int prev) && now - prev < 150) continue;
                lastThinkTick[p.thingIDNumber] = now;

                // Never hijack an active magic cast!
                if (p.CurJobDef == DefDatabase<JobDef>.GetNamedSilentFail("MO_ManaCast")) continue;

                try
                {
                    if (magicOn && p.TryGetComp<CompManaCore>()?.IsMage == true)
                    {
                        if (TrySmartMagicAction(p)) continue;
                    }
                    if (generalOn)
                    {
                        TrySmartGeneralSurvival(p);
                    }
                }
                catch
                {
                    // Never break tick loop for a single pawn edge case
                }
            }
        }

        // =========================================================================
        // PART 1: Autonomous Magic AI (Preset-aware + Burnout-safe + Capture-safe)
        // =========================================================================

        private bool TrySmartMagicAction(Pawn p)
        {
            CompManaCore core = p.TryGetComp<CompManaCore>();
            CompManaCast mc = p.TryGetComp<CompManaCast>();
            if (core == null || mc == null) return false;

            // V7: Respect player's individual IF -> THEN AI automation toggles!
            var rules = GameComponent_ConcordanceV6.Self?.aiRules;
            bool RuleOn(string cond) => rules == null || rules.FirstOrDefault(r => r.conditionLabel == cond)?.enabled != false;

            float manaRatio = mc.MaxMana > 0f ? mc.Mana / mc.MaxMana : 0f;
            // V7: IF LowMana -> auto-drink MO_Potion_Mana_* from inventory or nearby ground!
            if (manaRatio < 0.25f && RuleOn("LowMana") && !p.InMentalState && p.CurJobDef != JobDefOf.Ingest)
            {
                Thing pot = p.inventory?.innerContainer?.FirstOrDefault(t => t.def.defName.StartsWith("MO_Potion_Mana_"))
                    ?? GenRadial.RadialDistinctThingsAround(p.Position, map, 8f, true)
                        .FirstOrDefault(t => t.Spawned && t.def.defName.StartsWith("MO_Potion_Mana_") && p.CanReserveAndReach(t, PathEndMode.ClosestTouch, Danger.Some));
                if (pot != null)
                {
                    Job drink = JobMaker.MakeJob(JobDefOf.Ingest, pot);
                    drink.count = 1;
                    p.jobs.TryTakeOrderedJob(drink, JobTag.SatisfyingNeeds);
                    return true;
                }
            }
            // #16 Avoid pushing core into burnout below 18% mana unless emergency heal!
            bool emergencyLowHp = p.health.summaryHealth.SummaryHealthPercent < 0.45f;
            if (manaRatio < 0.18f && !emergencyLowHp) return false;

            var known = core.KnownSpells()?.ToList();
            if (known == null || known.Count == 0) return false;

            MagePreset preset = GameComponent_ConcordanceV4.Self?.GetPreset(p) ?? MagePreset.Balanced;
            bool vowOfMercy = p.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_VowOfMercy) == true;
            List<Pawn> hostiles = FindVisibleHostiles(p, 26f);
            bool inCombat = hostiles.Count > 0 || p.Drafted;

            // Priority 1: Emergency self-defense / heal / stop bleeding
            if (emergencyLowHp || IsBadlyBleeding(p))
            {
                SpellDef healSp = PickSpell(known, s => s.defName.Contains("Mend") || s.defName.Contains("Heal") || s.defName.Contains("Salve") || s.defName.Contains("Sanctuary"));
                if (healSp != null && TryCastNative(p, healSp, p)) return true;
                SpellDef shieldSp = PickSpell(known, s => s.defName.Contains("Shield") || s.defName.Contains("Ward") || s.defName.Contains("VoidShell") || s.defName.Contains("Hide"));
                if (shieldSp != null && TryCastNative(p, shieldSp, p)) return true;
            }

            // Priority 2: Extinguish nearby fires or clear toxic gas automatically (Peaceful / Balanced!)
            if (preset != MagePreset.Combat || !inCombat)
            {
                if (RuleOn("FireInside"))
                {
                    Fire nearFire = GenRadial.RadialDistinctThingsAround(p.Position, map, 10f, true).OfType<Fire>().FirstOrDefault();
                    if (nearFire != null)
                    {
                        SpellDef rain = PickSpell(known, s => s.defName.Contains("RainSquall") || s.defName.Contains("SovereignTempest"));
                        if (rain != null && TryCastNative(p, rain, nearFire.Position)) return true;
                    }
                }
                if (map.gasGrid != null && HasGasNear(p.Position, 6f))
                {
                    SpellDef clearGas = PickSpell(known, s => s.defName.Contains("ClearSkies") || s.defName.Contains("PurgeStink") || s.defName.Contains("NeutralizeField"));
                    if (clearGas != null && TryCastNative(p, clearGas, p.Position)) return true;
                }
                // Calm nearby manhunting beast!
                Pawn manhunter = map.mapPawns.AllPawnsSpawned.FirstOrDefault(a =>
                    !a.Dead && a.RaceProps.Animal && a.InMentalState && a.Position.DistanceTo(p.Position) <= 12f);
                if (manhunter != null)
                {
                    SpellDef calm = PickSpell(known, s => s.defName.Contains("CalmBeast") || s.defName.Contains("MassPacifyFauna"));
                    if (calm != null && TryCastNative(p, calm, manhunter.Position)) return true;
                }
                // Heal critically injured nearby ally when calm
                if (RuleOn("AllyBleeding"))
                {
                    Pawn hurtAlly = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(a =>
                        a != p && !a.Dead && (a.health.summaryHealth.SummaryHealthPercent < 0.60f || IsBadlyBleeding(a))
                        && a.Position.DistanceTo(p.Position) <= 14f);
                    if (hurtAlly != null)
                    {
                        SpellDef healAlly = PickSpell(known, s => s.defName.Contains("Mend") || s.defName.Contains("Heal") || s.defName.Contains("Sanctuary") || s.defName.Contains("Salve"));
                        if (healAlly != null && TryCastNative(p, healAlly, hurtAlly.Position)) return true;
                    }
                }
            }

            // Priority 3: Tactical Combat Casting (Combat / Balanced when hostiles visible!)
            if (inCombat && hostiles.Count > 0 && preset != MagePreset.Peaceful)
            {
                Pawn target = hostiles
                    .OrderBy(h => h.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_CaptureMark) == true ? 0 : 1)
                    .ThenBy(h => h.Position.DistanceTo(p.Position))
                    .FirstOrDefault();
                if (target == null) return false;

                bool captureMode = vowOfMercy || target.health?.hediffSet?.HasHediff(ConcordanceDefOf.MOC_CaptureMark) == true;

                // Disarm armed shooters automatically with Magnetism! (honors IF->THEN RangedClose rule)
                if (RuleOn("RangedClose") && target.equipment?.Primary != null && target.equipment.Primary.def.IsRangedWeapon)
                {
                    SpellDef yank = PickSpell(known, s => s.defName.Contains("YankArms") || s.defName.Contains("EmpArc") || s.defName.Contains("Magnet"));
                    if (yank != null && TryCastNative(p, yank, target.Position)) return true;
                }

                // Offer surrender to wavering / unarmed foes! (honors IF->THEN UnarmedFoe rule)
                if (RuleOn("UnarmedFoe") && ResolveUtility.ComputeResolve(target) <= 45f)
                {
                    SpellDef offer = PickSpell(known, s => s.defName.Contains("OfferSurrender") || s.defName.Contains("ParoleEcho") || s.defName.Contains("Pacify"));
                    if (offer != null && TryCastNative(p, offer, target.Position)) return true;
                }

                // Non-lethal priority when CaptureMark or VowOfMercy active
                if (captureMode)
                {
                    SpellDef nl = PickSpell(known, s => s.affinity == "Restraint" || s.affinity == "Dream" || s.defName.Contains("Stun") || s.defName.Contains("Calm"));
                    if (nl != null && TryCastNative(p, nl, target)) return true;
                    return false; // NEVER auto-nuke a Capture-Marked target!
                }

                // Friendly shield buff when facing 3+ foes
                if (hostiles.Count >= 3 && manaRatio >= 0.45f)
                {
                    SpellDef squadShield = PickSpell(known, s => s.defName.Contains("Shield") || s.defName.Contains("WardDome") || s.defName.Contains("BattleOrder"));
                    if (squadShield != null && TryCastNative(p, squadShield, p)) return true;
                }

                // Offensive / control cast respecting mana floor
                if (manaRatio >= 0.30f)
                {
                    SpellDef atk = PickSpell(known, s => s.affinity == "Magnetism" || s.affinity == "Gravity" || s.affinity == "Rift" || s.affinity == "Restraint");
                    if (atk != null && TryCastNative(p, atk, target)) return true;
                }
            }

            // Priority 4: Peaceful utility (read battle echoes when idle)
            if (!inCombat && !p.Drafted && (p.CurJobDef == null || p.CurJobDef == JobDefOf.Wait_Wander))
            {
                if (GameComponent_ConcordanceV4.Self?.CountEchoes(map) > 0)
                {
                    SpellDef echo = PickSpell(known, s => s.defName.Contains("Echo"));
                    if (echo != null && TryCastNative(p, echo, p)) return true;
                }
            }

            return false;
        }

        // =========================================================================
        // PART 2: General Autonomous Survival, Combat Retreat & Night Watch AI
        //         (Improves ALL colonists, not just mages!)
        // =========================================================================

        private void TrySmartGeneralSurvival(Pawn p)
        {
            if (p.IsPrisoner || p.health == null) return;
            // Don't override direct player draft clicks unless dying in gas/fire
            bool inHazardGas = map.gasGrid != null && map.gasGrid.DensityAt(p.Position, GasType.ToxGas) > 50;
            bool standingInFire = p.Position.GetFirstThing<Fire>(map) != null;
            bool inCorruption = GameComponent_ConcordanceV4.Self?.IsCellCorrupted(map, p.Position) == true;

            // 1. Escape toxic gas / burning tile immediately
            if (inHazardGas || standingInFire)
            {
                if (CellFinder.TryFindRandomCellNear(p.Position, map, 5,
                    c => c.Walkable(map) && c.GetFirstThing<Fire>(map) == null && (map.gasGrid == null || map.gasGrid.DensityAt(c, GasType.ToxGas) == 0),
                    out IntVec3 safe))
                {
                    p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, safe), JobTag.Misc);
                    return;
                }
            }

            // 2. Beat adjacent fires proactively if undrafted and healthy
            if (!p.Drafted && p.CurJobDef != JobDefOf.BeatFire && p.health.summaryHealth.SummaryHealthPercent > 0.55f)
            {
                Fire adj = GenRadial.RadialDistinctThingsAround(p.Position, map, 3f, true).OfType<Fire>().FirstOrDefault();
                if (adj != null && p.CanReserveAndReach(adj, PathEndMode.Touch, Danger.Deadly))
                {
                    p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.BeatFire, adj), JobTag.Misc);
                    return;
                }
            }

            // 3. Tactical self-preservation retreat when heavily injured & enemy close (undrafted)
            List<Pawn> closeFoes = FindVisibleHostiles(p, 11f);
            if (!p.Drafted && closeFoes.Count > 0 && (p.health.summaryHealth.SummaryHealthPercent < 0.42f || IsBadlyBleeding(p)))
            {
                Pawn threat = closeFoes[0];
                IntVec3 away = p.Position + (p.Position - threat.Position);
                if (CellFinder.TryFindRandomCellNear(away, map, 6, c => c.Walkable(map) && c.DistanceTo(threat.Position) > 13f, out IntVec3 retreat))
                {
                    p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, retreat), JobTag.Escaping);
                    return;
                }
            }

            // V7 List 3 #6: Abort suicidal non-combat jobs near visible hostiles / toxic gas
            if (!p.Drafted && p.CurJobDef != null)
            {
                string jdn = p.CurJobDef.defName;
                if (jdn == "Clean" || jdn == "HaulToCell" || jdn == "Mine" || jdn == "CutPlant" || jdn == "FinishFrame")
                {
                    List<Pawn> nearFoe14 = FindVisibleHostiles(p, 14f);
                    if (nearFoe14.Count > 0)
                    {
                        IntVec3 safe = GameComponent_ConcordanceV7.Self?.FindSafeHall(map) ?? map.Center;
                        p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, safe), JobTag.Escaping);
                        if (Rand.Chance(0.15f))
                            Messages.Message($"{p.LabelShortCap} прервал опасную работу рядом с врагом!", p, MessageTypeDefOf.NeutralEvent, false);
                        return;
                    }
                }
            }

            // V7 List 3 #4: Auto-escort kids & pets to safe hall during raids
            if (!p.Drafted && closeFoes.Count == 0 && FindVisibleHostiles(p, 35f).Count > 0 && p.ageTracker.AgeBiologicalYears >= 16)
            {
                IntVec3 safe = GameComponent_ConcordanceV7.Self?.FindSafeHall(map) ?? map.Center;
                foreach (Pawn dep in map.mapPawns.AllPawnsSpawned.Where(x => x.Faction == Faction.OfPlayer && !x.Dead && !x.Downed
                    && (x.RaceProps.Animal || (x.RaceProps.Humanlike && x.ageTracker.AgeBiologicalYears < 14))
                    && x.Position.DistanceTo(safe) > 10f && x.CurJobDef != JobDefOf.Goto))
                {
                    dep.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, safe), JobTag.Escaping);
                }
            }

            // V7 List 3 #5: Combat pairing (shield/melee colonist steps in front of nearby mage)
            if (!p.Drafted && closeFoes.Count > 0 && p.equipment?.Primary?.def?.IsMeleeWeapon == true && p.health.summaryHealth.SummaryHealthPercent > 0.65f)
            {
                Pawn fragileMage = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(a => a != p && !a.Dead && a.TryGetComp<CompManaCore>()?.IsMage == true && a.Position.DistanceTo(p.Position) <= 8f);
                if (fragileMage != null)
                {
                    Pawn threat = closeFoes[0];
                    IntVec3 screenCell = IntVec3.FromVector3((fragileMage.Position.ToVector3() + threat.Position.ToVector3()) * 0.5f);
                    if (screenCell.InBounds(map) && screenCell.Walkable(map) && p.Position.DistanceTo(screenCell) > 2f)
                    {
                        p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, screenCell), JobTag.Misc);
                        return;
                    }
                }
            }

            // V7 List 3 #7: Crisis role switching — builders/idle colonists switch to firefighting when 2+ fires burn
            if (!p.Drafted && p.CurJobDef != JobDefOf.BeatFire && p.health.summaryHealth.SummaryHealthPercent > 0.55f)
            {
                var fires = map.listerThings.ThingsOfDef(ThingDefOf.Fire);
                if (fires != null && fires.Count >= 2)
                {
                    Fire nearFire = fires.OfType<Fire>().OrderBy(f => f.Position.DistanceTo(p.Position)).FirstOrDefault(f => f.Position.DistanceTo(p.Position) <= 18f);
                    if (nearFire != null && p.CanReserveAndReach(nearFire, PathEndMode.Touch, Danger.Deadly))
                    {
                        p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.BeatFire, nearFire), JobTag.Misc);
                        return;
                    }
                }
            }

            // V7 List 3 #1: Pawns ask for help (seek doctor / Sanctuary when hurt or stressed)
            if (!p.Drafted && closeFoes.Count == 0 && (p.health.summaryHealth.SummaryHealthPercent < 0.7f || (p.needs?.mood?.CurLevelPercentage ?? 1f) < 0.30f))
            {
                if (p.CurJobDef == null || p.CurJobDef == JobDefOf.Wait_Wander)
                {
                    Pawn helper = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(a => a != p && !a.Dead && !a.Downed
                        && ((a.skills?.GetSkill(SkillDefOf.Medicine)?.Level ?? 0) >= 5 || a.TryGetComp<CompManaCore>()?.IsMage == true));
                    if (helper != null && helper.Position.DistanceTo(p.Position) > 4f)
                    {
                        p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, helper.Position), JobTag.Misc);
                        if (ConcordanceDefOf.MOC_Thought_Serenity != null && Rand.Chance(0.25f))
                            p.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
                        return;
                    }
                }
            }

            // V7 List 3 #2: Idle magic chats (boosts Intellectual XP & mood between nearby colonists)
            if (!p.Drafted && closeFoes.Count == 0 && (p.CurJobDef == null || p.CurJobDef == JobDefOf.Wait_Wander) && Rand.Chance(0.08f))
            {
                Pawn partner = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(a => a != p && !a.Dead && a.Position.DistanceTo(p.Position) <= 5f);
                if (partner != null)
                {
                    p.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(40f, true);
                    partner.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(40f, true);
                    if (ConcordanceDefOf.MOC_Thought_Serenity != null)
                    {
                        p.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
                        partner.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
                    }
                }
            }

            // 4. Step lightly off corrupted ground when idle
            if (!p.Drafted && inCorruption && (p.CurJobDef == null || p.CurJobDef == JobDefOf.Wait_Wander))
            {
                if (CellFinder.TryFindRandomCellNear(p.Position, map, 4, c => c.Walkable(map) && !GameComponent_ConcordanceV4.Self.IsCellCorrupted(map, c), out IntVec3 clean))
                {
                    p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, clean), JobTag.Misc);
                    return;
                }
            }

            // 5. Autonomous rescue of downed allies when safe
            if (!p.Drafted && closeFoes.Count == 0 && (p.CurJobDef == null || p.CurJobDef == JobDefOf.Wait_Wander || p.CurJobDef == JobDefOf.Clean))
            {
                Pawn downedAlly = map.mapPawns.FreeColonistsSpawned.FirstOrDefault(a =>
                    a != p && a.Downed && !a.InBed() && p.CanReserveAndReach(a, PathEndMode.ClosestTouch, Danger.Some));
                if (downedAlly != null)
                {
                    Building_Bed bed = RestUtility.FindBedFor(downedAlly, p, false, false);
                    if (bed != null)
                    {
                        Job rescue = JobMaker.MakeJob(JobDefOf.Rescue, downedAlly, bed);
                        rescue.count = 1;
                        p.jobs.TryTakeOrderedJob(rescue, JobTag.Misc);
                        return;
                    }
                }

                // 6. Auto-tend own bleeding when idle & safe
                if (IsBadlyBleeding(p) && p.CurJobDef != JobDefOf.TendPatient && !p.WorkTypeIsDisabled(WorkTypeDefOf.Doctor))
                {
                    Job selfTend = JobMaker.MakeJob(JobDefOf.TendPatient, p);
                    p.jobs.TryTakeOrderedJob(selfTend, JobTag.Misc);
                    return;
                }

                // 7. Auto-eat / sleep before mental break spiral
                if (p.needs?.food != null && p.needs.food.CurLevelPercentage < 0.14f)
                {
                    Thing food = FoodUtility.BestFoodSourceOnMap(p, p, false, out ThingDef fd);
                    if (food != null)
                    {
                        Job eat = JobMaker.MakeJob(JobDefOf.Ingest, food);
                        eat.count = FoodUtility.WillIngestStackCountOf(p, fd, FoodUtility.GetNutrition(p, food, fd));
                        p.jobs.TryTakeOrderedJob(eat, JobTag.SatisfyingNeeds);
                        return;
                    }
                }

                // 8. Auto Night Watch patrol near True-Sight lanterns (#40)
                if (ConcordanceMod.Settings?.enableAutoNightWatch == true && (GenLocalDate.HourInteger(map) >= 22 || GenLocalDate.HourInteger(map) <= 4))
                {
                    if (GameComponent_ConcordanceV4.Self?.GetPreset(p) == MagePreset.Balanced && p.needs?.rest?.CurLevelPercentage > 0.55f)
                    {
                        ThingDef lantern = DefDatabase<ThingDef>.GetNamedSilentFail("MOC_TrueSightLantern");
                        Thing target = lantern != null ? map.listerThings.ThingsOfDef(lantern).RandomElementWithFallback() : null;
                        if (target != null && target.Position.DistanceTo(p.Position) > 6f)
                        {
                            p.jobs.TryTakeOrderedJob(JobMaker.MakeJob(JobDefOf.Goto, target.Position), JobTag.Misc);
                        }
                    }
                }
            }
        }

        private List<Pawn> FindVisibleHostiles(Pawn p, float radius)
        {
            return map.mapPawns.AllPawnsSpawned
                .Where(x => !x.Dead && !x.Downed && x.HostileTo(p) && x.Position.DistanceTo(p.Position) <= radius && GenSight.LineOfSight(p.Position, x.Position, map))
                .ToList();
        }

        private bool IsBadlyBleeding(Pawn p) => p.health?.hediffSet?.BleedRateTotal > 0.15f;

        private bool HasGasNear(IntVec3 center, float radius)
        {
            foreach (IntVec3 c in GenRadial.RadialCellsAround(center, radius, true))
            {
                if (c.InBounds(map) && map.gasGrid.AnyGasAt(c)) return true;
            }
            return false;
        }

        private SpellDef PickSpell(List<SpellDef> known, Func<SpellDef, bool> predicate)
        {
            return known.FirstOrDefault(s => s != null && predicate(s));
        }

        private static System.Reflection.MethodInfo m_CanAim;
        private static bool initCanAim;

        private bool TryCastNative(Pawn pawn, SpellDef spell, LocalTargetInfo target)
        {
            if (spell == null || !ManaCastUtility.CanCast(pawn, spell, out _)) return false;
            SpellContext ctx = ManaCastUtility.ContextFor(pawn, spell);
            LocalTargetInfo resolved = spell.cast.aim == SpellAim.Self ? new LocalTargetInfo(pawn) : target;
            if (!initCanAim)
            {
                initCanAim = true;
                m_CanAim = HarmonyLib.AccessTools.Method(typeof(ManaAim), "CanAim");
            }
            bool canAim = m_CanAim != null
                ? (bool)m_CanAim.Invoke(null, new object[] { ctx, resolved })
                : resolved.IsValid && (spell.cast.aim == SpellAim.Self || (resolved.Cell.InBounds(map) && pawn.Position.DistanceTo(resolved.Cell) <= ctx.Range));
            if (!canAim) return false;
            CompManaCast comp = pawn.TryGetComp<CompManaCast>();
            if (comp == null) return false;
            JobDef castJobDef = DefDatabase<JobDef>.GetNamedSilentFail("MO_ManaCast");
            if (castJobDef == null) return false;
            Job job = JobMaker.MakeJob(castJobDef, resolved, LocalTargetInfo.Invalid, pawn);
            comp.Request(job, ctx);
            pawn.jobs.StartJob(job, JobCondition.InterruptForced, null, resumeCurJobAfterwards: true);
            GameComponent_ConcordanceV4.Self?.RecordLivingWeaponCast(pawn.equipment?.Primary, pawn);
            return true;
        }
    }
}
