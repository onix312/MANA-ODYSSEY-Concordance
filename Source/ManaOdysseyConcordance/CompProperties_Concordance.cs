using System.Collections.Generic;
using RimWorld;
using Verse;

namespace ManaOdysseyConcordance
{
    // --- Item Use CompProperties ---

    public class CompProperties_UseEffectLegalAwaken : CompProperties_UseEffect
    {
        public int bonusPoints = 2;
        public float recoveryHours = 6f;
        public float heatReduction = 0.25f;
        public bool forceRandomAffinity = false;
        public string fixedAffinity = null;
        public string sourceKey = "elixir";

        public CompProperties_UseEffectLegalAwaken()
        {
            compClass = typeof(CompUseEffect_LegalAwaken);
        }
    }

    public class CompProperties_UseEffectIllegalAwaken : CompProperties_UseEffect
    {
        public int bonusPoints = 2;
        public float starCost = 1.0f;
        public float mutationChance = 0.35f;
        public bool rollRareAffinity = false;
        public bool grantExtraSlot = false;
        public HediffDef penaltyHediff;
        public float penaltySeverity = 1.0f;
        public string sourceKey = "injector";

        public CompProperties_UseEffectIllegalAwaken()
        {
            compClass = typeof(CompUseEffect_IllegalAwaken);
        }
    }

    public class CompProperties_UseEffectLegalizeCore : CompProperties_UseEffect
    {
        public float heatReduction = 0.75f;

        public CompProperties_UseEffectLegalizeCore()
        {
            compClass = typeof(CompUseEffect_LegalizeCore);
        }
    }

    public class CompProperties_StolenCoreShard : CompProperties_UseEffect
    {
        public float starCost = 0.75f;
        public float scarChance = 0.25f;

        public CompProperties_StolenCoreShard()
        {
            compClass = typeof(CompStolenCoreShard);
        }
    }

    public class CompProperties_UseEffectCaptureOrb : CompProperties_UseEffect
    {
        public float radius = 4.5f;
        public float sedateSeverity = 0.92f;
        public bool autoCaptureMark = true;

        public CompProperties_UseEffectCaptureOrb()
        {
            compClass = typeof(CompUseEffect_CaptureOrb);
        }
    }

    public class CompProperties_UseEffectRestraintCuffs : CompProperties_UseEffect
    {
        public float durationSeconds = 120f;

        public CompProperties_UseEffectRestraintCuffs()
        {
            compClass = typeof(CompUseEffect_RestraintCuffs);
        }
    }

    // --- Building & Furniture CompProperties ---

    public class CompProperties_SerenityBrazier : CompProperties
    {
        public float radius = 8.5f;
        public float manaRegenBonus = 4.5f;
        public float serenityDurationSeconds = 90f;
        public int intervalTicks = 250;

        public CompProperties_SerenityBrazier()
        {
            compClass = typeof(CompSerenityBrazier);
        }
    }

    public class CompProperties_StasisAnchor : CompProperties
    {
        public float radius = 9.5f;
        public float sedateTickAdd = 0.14f;
        public int intervalTicks = 250;

        public CompProperties_StasisAnchor()
        {
            compClass = typeof(CompStasisAnchor);
        }
    }

    public class CompProperties_ManaBattery : CompProperties
    {
        public float maxStoredMana = 600f;
        public float passiveChargePerHour = 18f;
        public float transferAmount = 80f;

        public CompProperties_ManaBattery()
        {
            compClass = typeof(CompManaBattery);
        }
    }

    public class CompProperties_AwakeningCradle : CompProperties
    {
        public int durationTicks = 15000; // 6 in-game hours
        public int bonusPoints = 3;
        public int crystalCost = 2;

        public CompProperties_AwakeningCradle()
        {
            compClass = typeof(CompAwakeningCradle);
        }
    }

    public class CompProperties_CoreExtractor : CompProperties
    {
        public float starCost = 1.5f;
        public float killChance = 0.35f;
        public ThingDef shardDef;

        public CompProperties_CoreExtractor()
        {
            compClass = typeof(CompCoreExtractor);
        }
    }

    public class CompProperties_ConcordanceRune : CompProperties
    {
        public string runeKind = "Stun"; // Stun, Drain, Alarm, Pacify
        public float radius = 2.6f;
        public float power = 1.0f;
        public int durationTicks = 18000;

        public CompProperties_ConcordanceRune()
        {
            compClass = typeof(CompConcordanceRune);
        }
    }

    public class CompProperties_ManaBed : CompProperties
    {
        public float manaRestorePerTickRare = 6.5f;
        public float restRestoreBonus = 0.02f;

        public CompProperties_ManaBed()
        {
            compClass = typeof(CompManaBed);
        }
    }

    public class CompProperties_AuraLamp : CompProperties
    {
        public float radius = 6.5f;
        public int intervalTicks = 500;

        public CompProperties_AuraLamp()
        {
            compClass = typeof(CompAuraLamp);
        }
    }

    public class CompProperties_ConcordanceDecoy : CompProperties
    {
        public int lifeTicks = 900; // 15 seconds
        public float tauntRadius = 11f;
        public float dazzleRadius = 4.5f;

        public CompProperties_ConcordanceDecoy()
        {
            compClass = typeof(CompConcordanceDecoy);
        }
    }

    public class CompProperties_VoidTether : CompProperties_UseEffect
    {
        public float manaRestore = 180f;
        public float starCost = 0.5f;

        public CompProperties_VoidTether()
        {
            compClass = typeof(CompUseEffect_VoidTether);
        }
    }
}
