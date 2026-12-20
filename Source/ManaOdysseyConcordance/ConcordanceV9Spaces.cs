using System;
using System.Collections.Generic;
using ManaOdyssey.Core;
using RimWorld;
using UnityEngine;
using Verse;

namespace ManaOdysseyConcordance
{
    /// <summary>Mechanic 41: Pocket dimension types.</summary>
    public enum PocketSpaceKind
    {
        Vault = 0,
        Sanctuary = 1,
        Lab = 2,
        Garden = 3
    }

    public class PocketDimensionRecord : IExposable
    {
        public int id;
        public PocketSpaceKind kind = PocketSpaceKind.Vault;
        public float stability = 85f;
        public int storedSilver = 0;
        public int storedSteel = 0;
        public int storedCrystals = 0;
        public int tier = 1;

        public void ExposeData()
        {
            Scribe_Values.Look(ref id, "id", 0);
            Scribe_Values.Look(ref kind, "kind", PocketSpaceKind.Vault);
            Scribe_Values.Look(ref stability, "stability", 85f);
            Scribe_Values.Look(ref storedSilver, "storedSilver", 0);
            Scribe_Values.Look(ref storedSteel, "storedSteel", 0);
            Scribe_Values.Look(ref storedCrystals, "storedCrystals", 0);
            Scribe_Values.Look(ref tier, "tier", 1);
        }
    }

    /// <summary>Mechanic 43: 10 specialized arcane room archetypes.</summary>
    public enum SpecializedRoomKind
    {
        GrandLibrary = 0,
        AlchemyLab = 1,
        DuelDojo = 2,
        CoreSanctuary = 3,
        RuneWorkshop = 4,
        GolemFoundry = 5,
        DreamDormitory = 6,
        CouncilChamber = 7,
        ManaConservatory = 8,
        RiftObservatory = 9
    }

    /// <summary>Mechanic 44: Arcane transit modes.</summary>
    public enum ArcaneTransportKind
    {
        LeySkiff = 0,
        AstralPortal = 1,
        WindGale = 2,
        GolemCaravan = 3
    }

    /// <summary>
    /// Stage 10 (alpha.9): Mechanics 41 (Pocket Dimensions), 42 (Living Buildings),
    /// 43 (10 Specialized Rooms), 44 (Arcane Transport), and 45 (Mobile Colony Citadel).
    /// </summary>
    public static class ConcordanceV9Spaces
    {
        public const int RoomCount = 10;

        public static void EnsurePockets(GameComponent_ConcordanceV9 gc)
        {
            if (gc == null) return;
            if (gc.pocketDimensions == null) gc.pocketDimensions = new List<PocketDimensionRecord>();
            if (gc.pocketDimensions.Count > 0) return;
            for (int i = 0; i < 4; i++)
            {
                gc.pocketDimensions.Add(new PocketDimensionRecord
                {
                    id = i,
                    kind = (PocketSpaceKind)i,
                    stability = 80f + i * 2f,
                    tier = 1
                });
            }
        }

        public static bool IsRoomConsecrated(GameComponent_ConcordanceV9 gc, SpecializedRoomKind kind)
        {
            if (gc == null) return false;
            return (gc.consecratedRoomsMask & (1 << (int)kind)) != 0;
        }

        public static int CountConsecratedRooms(GameComponent_ConcordanceV9 gc)
        {
            if (gc == null) return 0;
            int n = 0;
            for (int i = 0; i < RoomCount; i++)
                if ((gc.consecratedRoomsMask & (1 << i)) != 0) n++;
            return n;
        }

        public static void ProcessRareTick(GameComponent_ConcordanceV9 gc, ConcordanceV9Settings cfg, List<Pawn> mages, int rareTicks)
        {
            if (gc == null || cfg == null || rareTicks <= 0) return;
            bool doPocketLiving = cfg.IsModuleActive(ConcordanceV9Module.PocketDimensionsAndLiving);
            bool doRoomsTransit = cfg.IsModuleActive(ConcordanceV9Module.RoomsTransportMobile);
            if (!doPocketLiving && !doRoomsTransit) return;

            if (doPocketLiving)
            {
                EnsurePockets(gc);
                // Pocket stability drifts gently; V8 storage/grid keeps them anchored
                float regen = 0f;
                for (int i = 0; i < gc.pocketDimensions.Count; i++)
                {
                    var pd = gc.pocketDimensions[i];
                    if (pd == null) continue;
                    float drift = gc.manaGridEnergy > 15f ? 0.3f * pd.tier : -0.6f;
                    pd.stability = Mathf.Clamp(pd.stability + drift, 10f, 100f);
                    if (pd.kind == PocketSpaceKind.Garden && pd.stability >= 50f) regen += 0.35f * pd.tier;
                    if (pd.kind == PocketSpaceKind.Lab && pd.stability >= 50f)
                        V7Reflect.BoostCurrentResearch(0.8f * pd.tier, mages != null && mages.Count > 0 ? mages[0] : null);
                }

                // Mechanic 42: Living buildings pulse resonance from V8 storage network
                int activeStructures = GameComponent_ConcordanceStorageNet.Self?.ActiveStorages()?.Count ?? 0;
                if (activeStructures > 0)
                {
                    gc.livingBuildingResonance = Mathf.Min(1000f, gc.livingBuildingResonance + 0.5f * activeStructures);
                    gc.livingBuildingLevel = Mathf.Clamp(1 + (int)(gc.livingBuildingResonance / 180f), 1, 5);
                    regen += 0.4f * activeStructures + 0.3f * gc.livingBuildingLevel;
                }
                if (regen > 0f)
                    gc.manaGridEnergy = Mathf.Min(gc.manaGridCapacity, gc.manaGridEnergy + regen);
            }

            if (doRoomsTransit)
            {
                int roomCount = CountConsecratedRooms(gc);
                if (gc.mobileCitadelActive)
                {
                    float odysseyMult = ConcordanceV9DLC.HasOdyssey ? 1.35f : 1.0f;
                    gc.mobileCitadelCharge = Mathf.Min(100f, gc.mobileCitadelCharge + 1.2f * gc.mobileCitadelTier * odysseyMult);
                    gc.manaGridEnergy = Mathf.Min(gc.manaGridCapacity, gc.manaGridEnergy + 0.8f * gc.mobileCitadelTier * odysseyMult);
                }

                HediffDef sanctumDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_LivingSanctum");
                HediffDef transitDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ArcaneTransit");
                if (mages != null)
                {
                    for (int i = 0; i < mages.Count; i++)
                    {
                        Pawn p = mages[i];
                        if (p == null || p.Dead || !p.Spawned) continue;
                        if (roomCount > 0 && sanctumDef != null)
                        {
                            Room room = p.GetRoom();
                            if (room != null && !room.PsychologicallyOutdoors && room.CellCount >= 9)
                                EnsureHediff(p, sanctumDef, 0.5f);
                        }
                        if (roomCount > 0 && IsRoomConsecrated(gc, SpecializedRoomKind.GrandLibrary))
                        {
                            var lit = gc.GetOrCreateLiteracy(p);
                            if (lit != null) lit.xp = Mathf.Min(500, lit.xp + 1);
                        }
                        if (gc.mobileCitadelActive && transitDef != null)
                            EnsureHediff(p, transitDef, 0.5f);
                    }
                }
            }
        }

        public static bool TryStabilizePocket(int pocketId)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null) return false;
            EnsurePockets(gc);
            if (pocketId < 0 || pocketId >= gc.pocketDimensions.Count) return false;
            if (gc.manaGridEnergy < 16f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(16), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            var pd = gc.pocketDimensions[pocketId];
            gc.manaGridEnergy -= 16f;
            pd.stability = 100f;
            pd.tier = Mathf.Min(5, pd.tier + 1);
            Messages.Message("MOC_V9_Pocket_Stabilized".Translate(("MOC_V9_Pkt_" + pd.kind).Translate(), pd.tier),
                MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryDepositSilverToPocket(Pawn actor, int pocketId, int amount)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            Map map = actor?.Map ?? Find.CurrentMap;
            if (gc == null || map == null || amount <= 0) return false;
            EnsurePockets(gc);
            if (pocketId < 0 || pocketId >= gc.pocketDimensions.Count) return false;
            if (map.resourceCounter.GetCount(ThingDefOf.Silver) < amount)
            {
                Messages.Message("MOC_V9_Msg_NotEnoughSilver".Translate(amount), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            ConsumeThing(map, ThingDefOf.Silver, amount);
            gc.pocketDimensions[pocketId].storedSilver += amount;
            Messages.Message("MOC_V9_Pocket_Deposited".Translate(amount, gc.pocketDimensions[pocketId].storedSilver),
                MessageTypeDefOf.TaskCompletion, false);
            return true;
        }

        public static bool TryWithdrawSilverFromPocket(Pawn actor, int pocketId, int amount)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            Map map = actor?.Map ?? Find.CurrentMap;
            if (gc == null || map == null || amount <= 0) return false;
            EnsurePockets(gc);
            if (pocketId < 0 || pocketId >= gc.pocketDimensions.Count) return false;
            var pd = gc.pocketDimensions[pocketId];
            int take = Mathf.Min(amount, pd.storedSilver);
            if (take <= 0) return false;
            pd.storedSilver -= take;
            Thing s = ThingMaker.MakeThing(ThingDefOf.Silver);
            s.stackCount = take;
            IntVec3 cell = actor != null && actor.Spawned ? actor.Position : DropCellFinder.TradeDropSpot(map);
            GenPlace.TryPlaceThing(s, cell, map, ThingPlaceMode.Near);
            Messages.Message("MOC_V9_Pocket_Withdrawn".Translate(take, pd.storedSilver),
                MessageTypeDefOf.TaskCompletion, false);
            return true;
        }

        public static bool TryAwakenLivingBuilding(Pawn actor)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null) return false;
            if (gc.manaGridEnergy < 24f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(24), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 24f;
            gc.livingBuildingResonance = Mathf.Min(1000f, gc.livingBuildingResonance + 120f);
            gc.livingBuildingLevel = Mathf.Clamp(1 + (int)(gc.livingBuildingResonance / 180f), 1, 5);
            HediffDef sanctumDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_LivingSanctum");
            if (actor != null && sanctumDef != null) EnsureHediff(actor, sanctumDef, 0.6f);
            Messages.Message("MOC_V9_Living_Awakened".Translate(gc.livingBuildingLevel, gc.livingBuildingResonance.ToString("0")),
                MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryConsecrateRoom(Pawn actor, SpecializedRoomKind kind)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null) return false;
            int bit = 1 << (int)kind;
            if ((gc.consecratedRoomsMask & bit) != 0)
            {
                gc.consecratedRoomsMask &= ~bit;
                return true;
            }
            if (gc.manaGridEnergy < 18f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(18), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 18f;
            gc.consecratedRoomsMask |= bit;
            HediffDef sanctumDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_LivingSanctum");
            if (actor != null && sanctumDef != null) EnsureHediff(actor, sanctumDef, 0.5f);
            Messages.Message("MOC_V9_Room_Consecrated".Translate(("MOC_V9_Room_" + kind).Translate(), CountConsecratedRooms(gc)),
                MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryArcaneTransport(Pawn actor, ArcaneTransportKind mode)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            Map map = actor?.Map ?? Find.CurrentMap;
            if (gc == null || actor == null || map == null) return false;
            if (gc.manaGridEnergy < 14f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(14), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            gc.manaGridEnergy -= 14f;
            gc.arcaneTransitsTotal++;

            HediffDef transitDef = DefDatabase<HediffDef>.GetNamedSilentFail("MOC_V9_ArcaneTransit");
            if (transitDef != null) EnsureHediff(actor, transitDef, 0.6f);

            if (mode == ArcaneTransportKind.AstralPortal && actor.Spawned)
            {
                IntVec3 center = DropCellFinder.TradeDropSpot(map);
                IntVec3 dest = CellFinder.RandomClosewalkCellNear(center, map, 4);
                if (dest.IsValid && dest.Walkable(map))
                {
                    actor.Position = dest;
                    actor.Notify_Teleported(true, true);
                }
            }
            else if (mode == ArcaneTransportKind.GolemCaravan)
            {
                Thing st = ThingMaker.MakeThing(ThingDefOf.Steel);
                st.stackCount = 15;
                GenPlace.TryPlaceThing(st, actor.Position, map, ThingPlaceMode.Near);
            }

            Messages.Message("MOC_V9_Trans_Done".Translate(actor.LabelShortCap, ("MOC_V9_Trans_" + mode).Translate()),
                actor, MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        public static bool TryToggleMobileCitadel(Pawn actor)
        {
            var gc = GameComponent_ConcordanceV9.Self;
            if (gc == null) return false;
            if (!gc.mobileCitadelActive && gc.manaGridEnergy < 25f)
            {
                Messages.Message("MOC_V9_Msg_NeedGridEnergy".Translate(25), MessageTypeDefOf.RejectInput, false);
                return false;
            }
            if (!gc.mobileCitadelActive)
            {
                gc.manaGridEnergy -= 25f;
                gc.mobileCitadelActive = true;
                gc.mobileCitadelCharge = Mathf.Min(100f, gc.mobileCitadelCharge + 25f);
                gc.mobileCitadelTier = Mathf.Clamp(1 + (int)(gc.mobileCitadelCharge / 25f), 1, 5);
            }
            else
            {
                gc.mobileCitadelActive = false;
            }
            Messages.Message((gc.mobileCitadelActive ? "MOC_V9_Mob_Activated" : "MOC_V9_Mob_Parked").Translate(gc.mobileCitadelTier),
                MessageTypeDefOf.PositiveEvent, false);
            return true;
        }

        private static void EnsureHediff(Pawn p, HediffDef def, float sev)
        {
            if (p?.health?.hediffSet == null || def == null) return;
            var h = p.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null)
            {
                h = HediffMaker.MakeHediff(def, p);
                h.Severity = sev;
                p.health.AddHediff(h);
            }
            else if (h.Severity < sev) h.Severity = sev;
        }

        private static void ConsumeThing(Map map, ThingDef def, int count)
        {
            int left = count;
            var list = map.listerThings.ThingsOfDef(def);
            for (int i = list.Count - 1; i >= 0 && left > 0; i--)
            {
                Thing t = list[i];
                int take = Mathf.Min(left, t.stackCount);
                t.SplitOff(take).Destroy();
                left -= take;
            }
        }
    }
}
