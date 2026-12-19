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
    // =========================================================================
    // #3 Prisoner Negotiation, Ransom, Word Release & Trial Dialog
    // =========================================================================

    public class Dialog_PrisonerNegotiation : Window
    {
        private readonly Pawn prisoner;
        public override Vector2 InitialSize => new Vector2(540f, 390f);

        public Dialog_PrisonerNegotiation(Pawn p)
        {
            prisoner = p;
            doCloseX = true;
            forcePause = true;
            absorbInputAroundWindow = true;
        }

        public override void DoWindowContents(Rect inRect)
        {
            Text.Font = GameFont.Medium;
            Widgets.Label(new Rect(0f, 0f, inRect.width, 32f), "MOC_Neg_Title".Translate(prisoner.LabelShortCap));
            Text.Font = GameFont.Small;

            float y = 40f;
            float wordRep = GameComponent_Concordance.Self?.GetWordRep(prisoner.Faction) ?? 0f;
            float resolve = ResolveUtility.ComputeResolve(prisoner);
            Widgets.Label(new Rect(0f, y, inRect.width, 24f), $"Resolve: {resolve:F0}%   |   Word Reputation: {wordRep:+0;-0;0}");
            y += 30f;

            // 1. Honest Safe Release (+Word Rep + House Rep + Peacemaker karma)
            if (Widgets.ButtonText(new Rect(0f, y, inRect.width, 36f), "MOC_Neg_Release".Translate()))
            {
                if (prisoner.Faction != null && !prisoner.Faction.IsPlayer)
                    GameComponent_Concordance.Self?.AdjustWordRep(prisoner.Faction, 8f);
                GameComponent_ConcordanceV4.Self.houseReputation = Mathf.Clamp(GameComponent_ConcordanceV4.Self.houseReputation + 5f, -100f, 100f);
                GameComponent_ConcordanceV4.Self.capturedAliveCount++;
                GameComponent_ConcordanceV4.Self.AddLog($"Честно отпущен пленный {prisoner.LabelShortCap} (+Репутация слова).");
                prisoner.guest?.SetGuestStatus(null);
                prisoner.mindState?.mentalStateHandler?.Reset();
                Close();
            }
            y += 42f;

            // 2. Ransom for Silver / Crystals
            if (Widgets.ButtonText(new Rect(0f, y, inRect.width, 36f), "MOC_Neg_Ransom".Translate()))
            {
                int silverAmt = 320 + Mathf.RoundToInt(Mathf.Max(0f, wordRep) * 12f);
                if (prisoner.Map != null)
                {
                    Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
                    sil.stackCount = silverAmt;
                    DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(prisoner.Map), prisoner.Map, new[] { sil }, 90, false, false, false);
                }
                GameComponent_ConcordanceV4.Self.AddLog($"Получен выкуп {silverAmt} серебра за {prisoner.LabelShortCap}.");
                prisoner.Destroy();
                Close();
            }
            y += 42f;

            // 3. Turn in Rogue Mage to Council for bounty (-0.6 stars + Silver)
            if (Widgets.ButtonText(new Rect(0f, y, inRect.width, 36f), "MOC_Neg_CouncilHandover".Translate()))
            {
                AwakeningAndControlUtil.ReduceCouncilHeat(0.60f, "Bounty handover");
                if (prisoner.Map != null)
                {
                    Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
                    sil.stackCount = 450;
                    DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(prisoner.Map), prisoner.Map, new[] { sil }, 90, false, false, false);
                }
                GameComponent_ConcordanceV4.Self.AddLog($"Передан Совету беглец {prisoner.LabelShortCap} (-0.6 зв., +450 серебра).");
                prisoner.Destroy();
                Close();
            }
            y += 42f;

            // 4. Colony Trial: Parole Collar + Join Colony on Probation!
            if (Widgets.ButtonText(new Rect(0f, y, inRect.width, 36f), "MOC_Neg_Parole".Translate()))
            {
                prisoner.SetFaction(Faction.OfPlayer);
                prisoner.guest?.SetGuestStatus(null);
                HediffDef parole = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_ParoleCollar");
                if (parole != null) prisoner.health.AddHediff(parole);
                GameComponent_ConcordanceV4.Self.AddLog($"{prisoner.LabelShortCap} принят в колонию на испытательный срок с браслетом надзора.");
                Close();
            }
            y += 42f;

            // 5. Word Persuasion (lowers resistance / converts via Reputation)
            if (Widgets.ButtonText(new Rect(0f, y, inRect.width, 36f), "MOC_Neg_Persuade".Translate()))
            {
                if (prisoner.guest != null)
                {
                    float drop = 6f + Mathf.Max(0f, wordRep) * 0.4f;
                    prisoner.guest.resistance = Mathf.Max(0f, prisoner.guest.resistance - drop);
                    Messages.Message($"MOC_Neg_ResistanceDrop".Translate(prisoner.LabelShortCap, drop.ToString("F1")), prisoner, MessageTypeDefOf.PositiveEvent, false);
                }
                Close();
            }
        }
    }

    // =========================================================================
    // V4 Living World Incidents (#4, #5, #29, #30, #32, #33, #52, #58, #65, #66, #73, #83, #13)
    // =========================================================================

    public class IncidentWorker_CouncilInquisitionRaid : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            float stars = GameComponent_Notoriety.Self?.Stars ?? 0f;
            if (stars < 2.5f) return false;
            Map map = (Map)parms.target;
            if (map == null || !CellFinder.TryFindRandomEdgeCellWith(c => c.Walkable(map), map, CellFinder.EdgeRoadChance_Hostile, out IntVec3 cell)) return false;

            Faction enemy = Find.FactionManager.FirstFactionOfDef(FactionDefOf.Pirate) ?? Find.FactionManager.RandomEnemyFaction();
            if (enemy == null) return false;

            int count = Mathf.Clamp(Mathf.RoundToInt(stars * 1.4f), 2, 7);
            for (int i = 0; i < count; i++)
            {
                PawnKindDef pk = DefDatabase<PawnKindDef>.GetNamedSilentFail("AncientSoldier") ?? DefDatabase<PawnKindDef>.GetNamedSilentFail("Mercenary_Gunner") ?? PawnKindDefOf.Colonist;
                Pawn p = PawnGenerator.GeneratePawn(pk, enemy);
                GenSpawn.Spawn(p, cell, map);
                AwakeningAndControlUtil.IllegalAwaken(p, 2, 0.3f, 0f, false, false, ConcordanceAffinities.All[Rand.Range(0, ConcordanceAffinities.All.Length)].Key, null, 0f, "inquisition");
            }
            GameComponent_ConcordanceV4.Self?.AddLog($"Прибыла облава Инквизиции Совета ({count} охотников)!");
            SendStandardLetter(parms, new TargetInfo(cell, map));
            return true;
        }
    }

    public class IncidentWorker_WorldExpeditionDrop : IncidentWorker
    {
        protected virtual string SiteLabel => "Astral Observatory";
        protected virtual string[] Rewards => new[] { "MO_ManaCrystal_Astral", "MO_ManaCrystal_Gravity", "MOC_ManaScroll_Single" };

        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            IntVec3 spot = DropCellFinder.TradeDropSpot(map);
            var loot = new List<Thing>();
            foreach (string dn in Rewards)
            {
                ThingDef td = DefDatabase<ThingDef>.GetNamedSilentFail(dn);
                if (td == null) continue;
                Thing t = ThingMaker.MakeThing(td);
                t.stackCount = Rand.Range(1, 3);
                loot.Add(t);
            }
            if (loot.Count == 0) loot.Add(ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal));
            DropPodUtility.DropThingsNear(spot, map, loot, 110, false, false, false);
            GameComponent_ConcordanceV4.Self?.AddLog($"Экспедиция: добыча из локации «{SiteLabel}».");
            SendStandardLetter(parms, new TargetInfo(spot, map));
            return true;
        }
    }

    public class IncidentWorker_AstralObservatory : IncidentWorker_WorldExpeditionDrop
    {
        protected override string SiteLabel => "Заброшенная обсерватория Астрала";
        protected override string[] Rewards => new[] { "MO_ManaCrystal_Astral", "MO_ManaCrystal_Rift", "MOC_Tome_Forbidden" };
    }

    public class IncidentWorker_GravSatellite : IncidentWorker_WorldExpeditionDrop
    {
        protected override string SiteLabel => "Упавший грави-спутник (Odyssey)";
        protected override string[] Rewards => new[] { "MO_ManaCrystal_Gravity", "MOC_MagneticBoots", "ComponentIndustrial" };
    }

    public class IncidentWorker_GhostCityCleanse : IncidentWorker_WorldExpeditionDrop
    {
        protected override string SiteLabel => "Очищенный город-призрак (Anomaly)";
        protected override string[] Rewards => new[] { "MO_ManaCrystal_Sanctum", "MOC_Amulet_QuietPulse", "MOC_HarmonyFocus" };
    }

    public class IncidentWorker_UndergroundAuction : IncidentWorker_WorldExpeditionDrop
    {
        protected override string SiteLabel => "Подпольный аукцион";
        protected override string[] Rewards => new[] { "MOC_FakeLicense", "MOC_BlackInjector", "MOC_Tome_Forbidden", "MOC_SmokeGrenadeTar" };
    }

    public class IncidentWorker_RuneLabyrinth : IncidentWorker_WorldExpeditionDrop
    {
        protected override string SiteLabel => "Рунный лабиринт";
        protected override string[] Rewards => new[] { "MO_ManaCrystal_Runes", "MO_ManaCrystal_Mirage", "MOC_MirrorShield" };
    }

    public class IncidentWorker_SleepingForest : IncidentWorker_WorldExpeditionDrop
    {
        protected override string SiteLabel => "Спящий лес";
        protected override string[] Rewards => new[] { "MOC_DreamCrystal", "MO_ManaCrystal_Beastcraft", "MOC_SleepDustPouch" };
    }

    public class IncidentWorker_MagePilgrimage : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            IntVec3 spot = DropCellFinder.TradeDropSpot(map);
            Thing sil = ThingMaker.MakeThing(ThingDefOf.Silver);
            sil.stackCount = Rand.Range(140, 340);
            Thing crys = ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal);
            crys.stackCount = Rand.Range(2, 5);
            DropPodUtility.DropThingsNear(spot, map, new[] { sil, crys }, 100, false, false, false);
            GameComponent_ConcordanceV4.Self.houseReputation = Mathf.Clamp(GameComponent_ConcordanceV4.Self.houseReputation + 4f, -100f, 100f);
            GameComponent_ConcordanceV4.Self.AddLog("Паломники магии оставили пожертвования вашему Домену!");
            SendStandardLetter(parms, new TargetInfo(spot, map));
            return true;
        }
    }

    public class IncidentWorker_MageTournament : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            foreach (Pawn p in map.mapPawns.FreeColonistsSpawned.Where(x => x.TryGetComp<CompManaCore>()?.IsMage == true))
            {
                p.skills?.GetSkill(SkillDefOf.Shooting)?.Learn(800f, true);
                p.skills?.GetSkill(SkillDefOf.Melee)?.Learn(800f, true);
                p.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_Serenity);
            }
            GameComponent_ConcordanceV4.Self.houseReputation = Mathf.Clamp(GameComponent_ConcordanceV4.Self.houseReputation + 6f, -100f, 100f);
            GameComponent_ConcordanceV4.Self.AddLog("Проведён мирный турнир магов: колония получила опыт и славу.");
            SendStandardLetter(parms, new TargetInfo(map.Center, map));
            return true;
        }
    }

    public class IncidentWorker_WanderingMentor : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            Pawn star = map.mapPawns.FreeColonistsSpawned.Where(x => x.TryGetComp<CompManaCore>()?.IsMage == true).RandomElementWithFallback();
            if (star != null)
            {
                AwakeningAndControlUtil.GrantBonusSpellPoints(star, 2);
                star.skills?.GetSkill(SkillDefOf.Intellectual)?.Learn(2200f, true);
                GameComponent_ConcordanceV4.Self.AddLog($"Странствующий мудрец обучил {star.LabelShortCap} (+2 очка чар).");
                SendStandardLetter(parms, star);
                return true;
            }
            return false;
        }
    }

    public class IncidentWorker_SeasonShift : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            int next = Rand.Range(1, 4); // 1=QuietMana, 2=RiftStorm, 3=AcademyFestival
            var gc = GameComponent_ConcordanceV4.Self;
            if (gc == null) return false;
            gc.currentSeasonEvent = next;
            gc.seasonEndTick = Find.TickManager.TicksGame + 300000; // 5 days
            string[] names = { "Обычный", "Неделя тихой маны", "Буря разломов", "Праздник Академии" };
            gc.AddLog($"Наступило сезонное явление: {names[next]}.");
            SendStandardLetter(parms, LookTargets.Invalid);
            return true;
        }
    }

    public class IncidentWorker_AncientGolemAwakens : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            PawnKindDef kd = DefDatabase<PawnKindDef>.GetNamedSilentFail("MOC_CrystalEaterKind");
            if (kd == null) return false;
            IntVec3 spot = DropCellFinder.TradeDropSpot(map);
            Pawn fam = PawnGenerator.GeneratePawn(kd, Faction.OfPlayer);
            GenSpawn.Spawn(fam, spot, map);
            GameComponent_ConcordanceV4.Self.golemsClaimed++;
            GameComponent_ConcordanceV4.Self.AddLog("Пробуждён и перепрограммирован древний страж-кристаллоед!");
            SendStandardLetter(parms, fam);
            return true;
        }
    }

    public class IncidentWorker_DoubleAgentRevealed : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            Pawn suspect = map.mapPawns.FreeColonistsSpawned.RandomElementWithFallback();
            if (suspect == null) return false;
            GameComponent_ConcordanceV4.Self?.doubleAgents.Add(suspect.thingIDNumber);
            GameComponent_ConcordanceV4.Self?.AddLog($"Подозрение: {suspect.LabelShortCap} может быть двойным агентом Совета (проверьте Летописью/Миражом)!");
            SendStandardLetter(parms, suspect);
            return true;
        }
    }

    public class IncidentWorker_PrisonerExchangeCaravan : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            var pris = map.mapPawns.PrisonersOfColonySpawned.ToList();
            if (pris.Count == 0) return false;
            Find.WindowStack.Add(new Dialog_PrisonerNegotiation(pris[0]));
            SendStandardLetter(parms, pris[0]);
            return true;
        }
    }

    public class IncidentWorker_RefugeeMageVillage : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            var gc = GameComponent_ConcordanceV4.Self;
            if (gc == null) return false;
            gc.refugeeSettlements++;
            gc.houseReputation = Mathf.Clamp(gc.houseReputation + 8f, -100f, 100f);
            Map map = (Map)parms.target;
            if (map != null)
            {
                Thing crys = ThingMaker.MakeThing(ConcordanceDefOf.MO_ManaCrystal);
                crys.stackCount = Rand.Range(4, 9);
                DropPodUtility.DropThingsNear(DropCellFinder.TradeDropSpot(map), map, new[] { crys }, 100, false, false, false);
            }
            gc.AddLog($"Поселение беженцев-магов #{gc.refugeeSettlements} вырасло рядом и прислало благодарность!");
            SendStandardLetter(parms, LookTargets.Invalid);
            return true;
        }
    }

    public class IncidentWorker_WeatherSiegeWarning : IncidentWorker
    {
        protected override bool TryExecuteWorker(IncidentParms parms)
        {
            Map map = (Map)parms.target;
            if (map == null) return false;
            WeatherDef rainDef = DefDatabase<WeatherDef>.GetNamedSilentFail("Rain");
            if (rainDef != null) map.weatherManager?.TransitionTo(rainDef);
            GameComponent_ConcordanceV4.Self?.AddLog("Погодная осада: враг выжидает непогоду — можно разогнать шторм школой Погоды!");
            SendStandardLetter(parms, new TargetInfo(map.Center, map));
            return true;
        }
    }
}
