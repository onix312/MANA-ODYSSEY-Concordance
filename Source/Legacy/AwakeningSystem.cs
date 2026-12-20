using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using ManaOdyssey.Core;
using ManaOdyssey.Council;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace ManaOdysseyConcordance
{
    [DefOf]
    public static class ConcordanceDefOf
    {
        public static HediffDef MOC_LicensedMage;
        public static HediffDef MOC_UnregisteredCore;
        public static HediffDef MOC_AwakeningRest;
        public static HediffDef MOC_CoreFracture;
        public static HediffDef MOC_AbyssalDebt;
        public static HediffDef MOC_ManaJitter;
        public static HediffDef MOC_HollowedCore;
        public static HediffDef MOC_Sedated;
        public static HediffDef MOC_Shackled;
        public static HediffDef MOC_CaptureMark;
        public static HediffDef MOC_VowOfMercy;
        public static HediffDef MOC_Lifelinked;
        public static HediffDef MOC_SerenityAura;
        public static HediffDef MOC_WeaponEmpower;
        public static HediffDef MOC_PhaseBanished;
        public static HediffDef MOC_MirageShroud;
        public static HediffDef MOC_ZeroG;
        public static HediffDef MOC_HeavyField;
        public static HediffDef MOC_TruceSilence;
        public static HediffDef MOC_LucidBliss;
        public static HediffDef MOC_SwornShield;
        public static HediffDef MOC_BannerUnity;
        public static HediffDef MOC_ManaSiphoned;
        public static HediffDef MOC_Dazzled;

        // V2 Defs
        public static HediffDef MOC_GuildRegistered;
        public static HediffDef MOC_AwakeningRecoil;
        public static HediffDef MOC_WeaponJam;
        public static HediffDef MOC_Tethered;
        public static HediffDef MOC_SurrenderOffer;
        public static HediffDef MOC_Surrendering;
        public static HediffDef MOC_JointRestraint;
        public static HediffDef MOC_ConvoyShield;
        public static HediffDef MOC_ConvoyPace;
        public static HediffDef MOC_RefractionWindow;
        public static HediffDef MOC_AntidoteDepot;
        public static HediffDef MOC_Coagulant;
        public static HediffDef MOC_TarSlow;
        public static HediffDef MOC_NightmareWaking;
        public static HediffDef MOC_BorrowedWake;
        public static HediffDef MOC_OathHold;
        public static HediffDef MOC_OathWork;
        public static HediffDef MOC_OathManaLoan;
        public static HediffDef MOC_BrokenOath;

        public static ThoughtDef MOC_Thought_LegalAwakening;
        public static ThoughtDef MOC_Thought_IllegalAwakening;
        public static ThoughtDef MOC_Thought_ExtractedCoreWitness;
        public static ThoughtDef MOC_Thought_AbyssalDread;
        public static ThoughtDef MOC_Thought_LucidDream;
        public static ThoughtDef MOC_Thought_Serenity;

        public static ThingDef MOC_StolenCoreShard;
        public static ThingDef MOC_CouncilCharter;
        public static ThingDef MOC_DecoyBeacon;
        public static ThingDef MO_ManaCrystal;

        static ConcordanceDefOf()
        {
            DefOfHelper.EnsureInitializedInCtor(typeof(ConcordanceDefOf));
        }
    }

    public static class AwakeningAndControlUtil
    {
        private static readonly FieldInfo f_Core_mage = AccessTools.Field(typeof(CompManaCore), "mage");
        private static readonly FieldInfo f_Core_affinity = AccessTools.Field(typeof(CompManaCore), "affinity");
        private static readonly FieldInfo f_Core_extraSlots = AccessTools.Field(typeof(CompManaCore), "extraSlots");
        private static readonly FieldInfo f_Core_castable = AccessTools.Field(typeof(CompManaCore), "castable");
        private static readonly FieldInfo f_Core_battle = AccessTools.Field(typeof(CompManaCore), "battle");
        private static readonly FieldInfo f_Core_bonuses = AccessTools.Field(typeof(CompManaCore), "bonuses");
        private static readonly FieldInfo f_Core_attuneKind = AccessTools.Field(typeof(CompManaCore), "attuneKind");
        private static readonly MethodInfo m_Core_Roll = AccessTools.Method(typeof(CompManaCore), "Roll");

        public static bool IsAlreadyMage(Pawn p)
        {
            CompManaCore core = p?.TryGetComp<CompManaCore>();
            return core != null && core.IsMage;
        }

        public static bool IsRegisteredWithConcordance(Pawn p)
        {
            if (p?.health?.hediffSet == null) return false;
            return (ConcordanceDefOf.MOC_LicensedMage != null && p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_LicensedMage))
                || (ConcordanceDefOf.MOC_GuildRegistered != null && p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_GuildRegistered));
        }

        public static void GrantBonusSpellPoints(CompManaCore core, int pts)
        {
            if (core != null && pts > 0) core.DevAddPoints(pts);
        }

        public static void GrantBonusSpellPoints(Pawn pawn, int pts)
        {
            CompManaCore core = pawn?.TryGetComp<CompManaCore>();
            if (core != null && pts > 0) core.DevAddPoints(pts);
        }

        public static bool SetCoreAffinity(CompManaCore core, string affinity, bool grantExtraSlot = false)
        {
            if (core == null) return false;
            try
            {
                m_Core_Roll?.Invoke(core, new object[] { null });
                f_Core_mage?.SetValue(core, true);
                if (!string.IsNullOrEmpty(affinity))
                    f_Core_affinity?.SetValue(core, affinity);
                if (grantExtraSlot && f_Core_extraSlots != null)
                {
                    int cur = (int)f_Core_extraSlots.GetValue(core);
                    f_Core_extraSlots.SetValue(core, cur + 1);
                }
                if (f_Core_attuneKind != null)
                {
                    int curKind = (int)f_Core_attuneKind.GetValue(core);
                    if (curKind < 1) f_Core_attuneKind.SetValue(core, (int)CompManaCore.AttuneKind.Single);
                }
                f_Core_castable?.SetValue(core, null);
                f_Core_battle?.SetValue(core, null);
                f_Core_bonuses?.SetValue(core, null);
                MagicStatDefOf.Changed();
                core.SyncTraits();
                return true;
            }
            catch (Exception e)
            {
                Log.Error($"{ConcordanceMod.LogPrefix} SetCoreAffinity failed: {e}");
                return false;
            }
        }

        public static string RollRareAffinity()
        {
            var candidates = Affinities.All
                .Where(a => a.kind == Affinities.Kind.Secondary || a.kind == Affinities.Kind.Primordial)
                .ToList();
            if (candidates.Count == 0) return CompManaCore.RollAffinity();
            return candidates.RandomElementByWeight(a => Mathf.Max(0.05f, a.weight)).key;
        }

        public static bool LegalAwaken(Pawn target, int bonusPoints, float recoveryHours, float heatReduction, string forcedAffinity, bool rollAnyAffinity, string sourceKey)
        {
            if (target == null) return false;
            CompManaCore core = target.TryGetComp<CompManaCore>();
            if (core == null) return false;

            bool wasMage = core.IsMage;
            if (!wasMage)
            {
                core.Awaken(true);
                if (!string.IsNullOrEmpty(forcedAffinity))
                    SetCoreAffinity(core, forcedAffinity);
                else if (rollAnyAffinity)
                    SetCoreAffinity(core, CompManaCore.RollAffinity());
            }

            if (bonusPoints > 0)
            {
                int pts = ConcordanceMod.Settings.allowLegalAwakeningDiscount ? bonusPoints : Mathf.Max(1, bonusPoints - 1);
                core.DevAddPoints(pts);
            }

            // Grant legal license, remove unregistered taint if any
            RemoveHediff(target, ConcordanceDefOf.MOC_UnregisteredCore);
            AddTimedHediff(target, ConcordanceDefOf.MOC_LicensedMage, -1f, 1.0f);
            if (recoveryHours > 0f)
                AddTimedHediff(target, ConcordanceDefOf.MOC_AwakeningRest, recoveryHours * 2500f / 60f, 1.0f);

            target.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_LegalAwakening);

            if (heatReduction > 0f)
                ReduceCouncilHeat(heatReduction, "MOC_Council_LegalAwaken".Translate(target.LabelShortCap.Named("PAWN")));

            string affLabel = core.Affinity != null ? Affinities.Label(core.Affinity) : "MO_Grimoire_RawMana".Translate().ToString();
            Messages.Message("MOC_Msg_LegalAwakened".Translate(target.LabelShortCap.Named("PAWN"), affLabel.Named("AFF"), bonusPoints.Named("PTS")),
                target, MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static bool IllegalAwaken(Pawn target, int bonusPoints, float starCost, float mutationChance,
            bool rollRareAffinity, bool grantExtraSlot, string forcedAffinity, HediffDef penaltyHediff, float penaltySeverity, string sourceKey)
        {
            if (target == null) return false;
            CompManaCore core = target.TryGetComp<CompManaCore>();
            if (core == null) return false;

            if (!core.IsMage)
            {
                core.Awaken(true);
            }

            string targetAff = !string.IsNullOrEmpty(forcedAffinity)
                ? forcedAffinity
                : (rollRareAffinity ? RollRareAffinity() : core.Affinity ?? CompManaCore.RollAffinity());
            SetCoreAffinity(core, targetAff, grantExtraSlot);

            if (bonusPoints > 0)
                core.DevAddPoints(bonusPoints);

            // Illegal unregistered core mark (unless already licensed — breaks license!)
            RemoveHediff(target, ConcordanceDefOf.MOC_LicensedMage);
            AddTimedHediff(target, ConcordanceDefOf.MOC_UnregisteredCore, -1f, 1.0f);

            if (penaltyHediff != null)
            {
                AddTimedHediff(target, penaltyHediff, -1f, penaltySeverity);
                if (penaltyHediff == ConcordanceDefOf.MOC_AbyssalDebt)
                {
                    target.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_AbyssalDread);
                    GameComponent_Concordance.Self?.RegisterAbyssalDebt(target);
                }
            }

            if (Rand.Chance(mutationChance))
            {
                AddTimedHediff(target, ConcordanceDefOf.MOC_CoreFracture, -1f, 0.7f);
            }

            target.needs?.mood?.thoughts?.memories?.TryGainMemory(ConcordanceDefOf.MOC_Thought_IllegalAwakening);

            float scaledStars = starCost * ConcordanceMod.Settings.illegalStarMultiplier;
            if (scaledStars > 0f && target.Faction == Faction.OfPlayer)
            {
                GameComponent_Notoriety.Raise(target, scaledStars,
                    "MOC_Council_IllegalAwaken".Translate(target.LabelShortCap.Named("PAWN")));
            }

            string affLabel = core.Affinity != null ? Affinities.Label(core.Affinity) : "MO_Grimoire_RawMana".Translate().ToString();
            Messages.Message("MOC_Msg_IllegalAwakened".Translate(target.LabelShortCap.Named("PAWN"), affLabel.Named("AFF")),
                target, MessageTypeDefOf.NegativeEvent);
            return true;
        }

        public static bool LegalizeCore(Pawn target, float heatReduction)
        {
            if (target == null) return false;
            CompManaCore core = target.TryGetComp<CompManaCore>();
            if (core == null || !core.IsMage) return false;

            RemoveHediff(target, ConcordanceDefOf.MOC_UnregisteredCore);
            AddTimedHediff(target, ConcordanceDefOf.MOC_LicensedMage, -1f, 1.0f);
            ReduceCouncilHeat(heatReduction, "MOC_Council_Legalized".Translate(target.LabelShortCap.Named("PAWN")));
            Messages.Message("MOC_Msg_CoreLegalized".Translate(target.LabelShortCap.Named("PAWN")),
                target, MessageTypeDefOf.PositiveEvent);
            return true;
        }

        public static void ReduceCouncilHeat(float amount, string reason)
        {
            GameComponent_Notoriety n = GameComponent_Notoriety.Self;
            if (n == null || amount <= 0f) return;
            try
            {
                MethodInfo lower = AccessTools.Method(typeof(GameComponent_Notoriety), "Lower");
                lower?.Invoke(n, new object[] { amount, reason });
            }
            catch
            {
                // Keep quiet if signature changes
            }
        }

        public static void ApplySedation(Pawn pawn, float addSeverity)
        {
            if (pawn == null || pawn.Dead || !pawn.RaceProps.IsFlesh || ConcordanceDefOf.MOC_Sedated == null) return;
            Hediff existing = pawn.health?.hediffSet?.GetFirstHediffOfDef(ConcordanceDefOf.MOC_Sedated);
            if (existing != null)
            {
                existing.Severity = Mathf.Clamp01(existing.Severity + addSeverity);
                HediffComp_Disappears disp = existing.TryGetComp<HediffComp_Disappears>();
                if (disp != null) disp.ticksToDisappear = Mathf.Max(disp.ticksToDisappear, 2400);
            }
            else
            {
                Hediff h = HediffMaker.MakeHediff(ConcordanceDefOf.MOC_Sedated, pawn);
                h.Severity = Mathf.Clamp01(addSeverity);
                pawn.health.AddHediff(h);
            }
        }

        public static void AddTimedHediff(Pawn pawn, HediffDef def, float durationSeconds, float severity = 1f)
        {
            if (pawn == null || pawn.Dead || def == null || pawn.health == null) return;
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (h == null)
            {
                h = HediffMaker.MakeHediff(def, pawn);
                h.Severity = severity;
                pawn.health.AddHediff(h);
            }
            else
            {
                h.Severity = Mathf.Max(h.Severity, severity);
            }
            if (durationSeconds > 0f)
            {
                HediffComp_Disappears disp = h.TryGetComp<HediffComp_Disappears>();
                if (disp != null) disp.ticksToDisappear = Mathf.Max(disp.ticksToDisappear, Mathf.RoundToInt(durationSeconds * 60f));
            }
        }

        public static void RemoveHediff(Pawn pawn, HediffDef def)
        {
            if (pawn == null || def == null || pawn.health?.hediffSet == null) return;
            Hediff h = pawn.health.hediffSet.GetFirstHediffOfDef(def);
            if (h != null) pawn.health.RemoveHediff(h);
        }

        public static void MarkForCapture(Pawn pawn)
        {
            if (pawn == null || pawn.Dead) return;
            AddTimedHediff(pawn, ConcordanceDefOf.MOC_CaptureMark, 180f, 1.0f);
            if (pawn.Map != null && pawn.Faction != Faction.OfPlayer && !pawn.IsPrisonerOfColony)
            {
                pawn.Map.designationManager.RemoveAllDesignationsOn(pawn);
            }
            // Gently drop weapon if hostile and downed/shackled
            if (pawn.Downed && pawn.equipment?.Primary != null && pawn.Map != null)
            {
                pawn.equipment.TryDropEquipment(pawn.equipment.Primary, out _, pawn.Position, false);
            }
        }

        public static bool TeleportToBestBed(Pawn pawn, bool preferPrisonBed)
        {
            if (pawn == null || pawn.Dead || pawn.Map == null) return false;
            Map map = pawn.Map;
            Building_Bed bed = null;

            if (preferPrisonBed)
            {
                bed = RestUtility.FindBedFor(pawn, pawn, false, false, GuestStatus.Prisoner);
                if (bed == null)
                {
                    bed = map.listerBuildings.AllBuildingsColonistOfClass<Building_Bed>()
                        .FirstOrDefault(b => b.ForPrisoners && !b.AnyOccupants && !b.IsForbidden(Faction.OfPlayer));
                }
            }
            else
            {
                bed = RestUtility.FindBedFor(pawn, pawn, false, false, GuestStatus.Guest)
                      ?? RestUtility.FindPatientBedFor(pawn);
            }

            if (bed == null) return false;
            IntVec3 dest = bed.Position;
            if (!dest.InBounds(map)) return false;

            pawn.Position = dest;
            pawn.Notify_Teleported(true, false);
            if (preferPrisonBed && pawn.guest != null && pawn.Faction != Faction.OfPlayer)
            {
                pawn.guest.SetGuestStatus(Faction.OfPlayer, GuestStatus.Prisoner);
                if (pawn.jobs != null)
                    pawn.jobs.StartJob(JobMaker.MakeJob(JobDefOf.LayDown, bed), Verse.AI.JobCondition.InterruptForced);
            }
            FleckMaker.ThrowLightningGlow(dest.ToVector3Shifted(), map, 1.2f);
            return true;
        }
    }

    // =========================================================================
    // Item Use Effects (Legal, Illegal, Legalize, Stolen Core, Capture, Cuffs)
    // =========================================================================

    public class CompUseEffect_LegalAwaken : CompUseEffect
    {
        public CompProperties_UseEffectLegalAwaken Props => (CompProperties_UseEffectLegalAwaken)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            CompManaCore core = p.TryGetComp<CompManaCore>();
            if (core == null) return "MOC_Err_NoCore".Translate();
            if (core.IsMage && !p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_UnregisteredCore))
                return "MOC_Err_AlreadyLicensedMage".Translate();
            return true;
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            AwakeningAndControlUtil.LegalAwaken(usedBy, Props.bonusPoints, Props.recoveryHours,
                Props.heatReduction, Props.fixedAffinity, Props.forceRandomAffinity, Props.sourceKey);
        }
    }

    public class CompUseEffect_IllegalAwaken : CompUseEffect
    {
        public CompProperties_UseEffectIllegalAwaken Props => (CompProperties_UseEffectIllegalAwaken)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            CompManaCore core = p.TryGetComp<CompManaCore>();
            if (core == null) return "MOC_Err_NoCore".Translate();
            return true;
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            AwakeningAndControlUtil.IllegalAwaken(usedBy, Props.bonusPoints, Props.starCost,
                Props.mutationChance, Props.rollRareAffinity, Props.grantExtraSlot,
                null, Props.penaltyHediff, Props.penaltySeverity, Props.sourceKey);
        }
    }

    public class CompUseEffect_LegalizeCore : CompUseEffect
    {
        public CompProperties_UseEffectLegalizeCore Props => (CompProperties_UseEffectLegalizeCore)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (!AwakeningAndControlUtil.IsAlreadyMage(p))
                return "MOC_Err_NotMage".Translate();
            if (p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_LicensedMage)
                && !p.health.hediffSet.HasHediff(ConcordanceDefOf.MOC_UnregisteredCore))
                return "MOC_Err_AlreadyLicensed".Translate();
            return true;
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            AwakeningAndControlUtil.LegalizeCore(usedBy, Props.heatReduction);
        }
    }

    public class CompStolenCoreShard : CompUseEffect
    {
        public string storedAffinity;
        public string victimName;

        public CompProperties_StolenCoreShard Props => (CompProperties_StolenCoreShard)props;

        public override void PostExposeData()
        {
            base.PostExposeData();
            Scribe_Values.Look(ref storedAffinity, "storedAffinity");
            Scribe_Values.Look(ref victimName, "victimName");
        }

        public override string TransformLabel(string label)
        {
            if (string.IsNullOrEmpty(storedAffinity)) return label;
            string aff = Affinities.Get(storedAffinity).HasValue ? Affinities.Label(storedAffinity) : storedAffinity;
            return $"{label} ({aff})";
        }

        public override string CompInspectStringExtra()
        {
            if (string.IsNullOrEmpty(storedAffinity)) return "MOC_Inspect_ShardEmpty".Translate();
            string aff = Affinities.Get(storedAffinity).HasValue ? Affinities.Label(storedAffinity) : storedAffinity;
            return "MOC_Inspect_ShardAffinity".Translate(aff.Named("AFF"), (victimName ?? "???").Named("VICTIM"));
        }

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            CompManaCore core = p.TryGetComp<CompManaCore>();
            if (core == null) return "MOC_Err_NoCore".Translate();
            return true;
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            string aff = !string.IsNullOrEmpty(storedAffinity) ? storedAffinity : CompManaCore.RollAffinity();
            AwakeningAndControlUtil.IllegalAwaken(usedBy, 2, Props.starCost, Props.scarChance,
                false, false, aff, ConcordanceDefOf.MOC_CoreFracture, 0.8f, "stolen_shard");
        }
    }

    public class CompUseEffect_CaptureOrb : CompUseEffect
    {
        public CompProperties_UseEffectCaptureOrb Props => (CompProperties_UseEffectCaptureOrb)props;

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            Map map = usedBy.Map;
            if (map == null) return;
            float r = Props.radius;
            int count = 0;
            foreach (Pawn p in map.mapPawns.AllPawnsSpawned.ToList())
            {
                if (p == usedBy || p.Dead || !p.HostileTo(usedBy)) continue;
                if (p.Position.DistanceTo(usedBy.Position) > r) continue;
                AwakeningAndControlUtil.ApplySedation(p, Props.sedateSeverity * ConcordanceMod.Settings.nonLethalSedatePower);
                AwakeningAndControlUtil.AddTimedHediff(p, ConcordanceDefOf.MOC_Shackled, 45f, 1.0f);
                if (Props.autoCaptureMark) AwakeningAndControlUtil.MarkForCapture(p);
                count++;
            }
            FleckMaker.ThrowDustPuffThick(usedBy.Position.ToVector3Shifted(), map, r, new Color(0.37f, 0.76f, 0.72f));
            Messages.Message("MOC_Msg_CaptureOrb".Translate(count.Named("N")), usedBy, MessageTypeDefOf.NeutralEvent);
        }
    }

    public class CompUseEffect_RestraintCuffs : CompUseEffect
    {
        public CompProperties_UseEffectRestraintCuffs Props => (CompProperties_UseEffectRestraintCuffs)props;

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            // Applies non-lethal calming ward around user (e.g., for taming mental breaks / prison riots)
            Map map = usedBy.Map;
            if (map == null) return;
            Pawn best = map.mapPawns.AllPawnsSpawned
                .Where(p => p != usedBy && !p.Dead && (p.HostileTo(usedBy) || p.InMentalState || p.IsPrisonerOfColony))
                .OrderBy(p => p.Position.DistanceTo(usedBy.Position))
                .FirstOrDefault(p => p.Position.DistanceTo(usedBy.Position) <= 8f);
            if (best == null) return;
            best.mindState?.mentalStateHandler?.CurState?.RecoverFromState();
            AwakeningAndControlUtil.AddTimedHediff(best, ConcordanceDefOf.MOC_Shackled, Props.durationSeconds, 1.0f);
            AwakeningAndControlUtil.ApplySedation(best, 0.45f);
            AwakeningAndControlUtil.MarkForCapture(best);
            Messages.Message("MOC_Msg_Restrained".Translate(best.LabelShortCap.Named("PAWN")), best, MessageTypeDefOf.PositiveEvent);
        }
    }

    public class CompUseEffect_VoidTether : CompUseEffect
    {
        public CompProperties_VoidTether Props => (CompProperties_VoidTether)props;

        public override AcceptanceReport CanBeUsedBy(Pawn p)
        {
            if (!AwakeningAndControlUtil.IsAlreadyMage(p)) return "MOC_Err_NotMage".Translate();
            return true;
        }

        public override void DoEffect(Pawn usedBy)
        {
            base.DoEffect(usedBy);
            ManaOdyssey.CompManaCast cast = usedBy.TryGetComp<ManaOdyssey.CompManaCast>();
            if (cast != null) cast.SetMana(cast.Mana + Props.manaRestore);
            GameComponent_Notoriety.Raise(usedBy, Props.starCost * ConcordanceMod.Settings.illegalStarMultiplier,
                "MOC_Council_VoidTether".Translate(usedBy.LabelShortCap.Named("PAWN")));
            FleckMaker.ThrowLightningGlow(usedBy.Position.ToVector3Shifted(), usedBy.Map, 1.3f);
        }
    }
}
