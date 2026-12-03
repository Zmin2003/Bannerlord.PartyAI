using Bannerlord.PartyAI.Domain;
using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using HarmonyLib;
using HarmonyLib.PatchBuilder;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors.AiBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace Bannerlord.PartyAI.Patches;

internal class AiVisitSettlementBehaviorPatches
{
    private static readonly MethodInfo? IsSuitableMethod = AccessTools.Method(
        typeof(AiVisitSettlementBehavior),
        "IsSettlementSuitableForVisitingCondition");
    private static readonly MethodInfo? GetNavigationMethod = AccessTools.Method(
        typeof(AiVisitSettlementBehavior),
        "GetBestNavigationDataForVisitingSettlement");
    private static readonly Type? SettlementNavigationDataType = typeof(AiVisitSettlementBehavior)
        .GetNestedType("SettlementNavigationData", BindingFlags.NonPublic | BindingFlags.Public);
    private static readonly FieldInfo? SettlementField = SettlementNavigationDataType?
        .GetField("Settlement", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
    private static readonly ConstructorInfo? SettlementNavigationDataCtor = SettlementNavigationDataType is null
        ? null
        : AccessTools.Constructor(
            SettlementNavigationDataType,
            [
                typeof(float),
                typeof(int),
                typeof(Settlement),
                typeof(MobileParty.NavigationType),
                typeof(bool),
                typeof(bool)
            ]);

    public static void Apply(Harmony harmony)
    {
        harmony.Patch<AiVisitSettlementBehavior>()
            .Method("GetApproximateVolunteersCanBeRecruitedDataFromSettlement")
                .Postfix(GetApproximateVolunteersCanBeRecruitedDataFromSettlementPostfix);

        if (IsSuitableMethod is null
            || !IsSuitableMethod.IsStatic
            || IsSuitableMethod.GetParameters().Length != 2
            || GetNavigationMethod is null
            || !GetNavigationMethod.IsStatic
            || GetNavigationMethod.GetParameters().Length != 6
            || SettlementNavigationDataType is null
            || SettlementField is null
            || SettlementNavigationDataCtor is null)
        {
            Debug.Print("[PartyAI] Skipping FillSettlementsToVisitWithDistancesAsDays patch: required AiVisitSettlementBehavior reflection targets or signatures did not match.");
            return;
        }

        harmony.Patch<AiVisitSettlementBehavior>()
            .Method("FillSettlementsToVisitWithDistancesAsDays")
                .Postfix(FillSettlementsToVisitWithDistancesAsDaysPostfix);
    }

    private static void GetApproximateVolunteersCanBeRecruitedDataFromSettlementPostfix(
        ref (int, float) __result,
        Hero hero,
        Settlement settlement)
    {
        if (settlement is null
            || settlement.Notables is null
            || SubModule.PartySettingsManager is null
            || !SubModule.PartySettingsManager.IsHeroManageable(hero)
            || hero.PartyBelongedTo == null
            || hero.PartyBelongedTo.Party is null
            || hero.PartyBelongedTo.LeaderHero != hero)
        {
            return;
        }

        MobileParty mobileParty = hero.PartyBelongedTo;
        PartyAiEntitySettings heroSettings = SubModule.PartySettingsManager.Settings(hero);

        if (!heroSettings.AllowRecruitment
            || heroSettings.Order?.Behavior is PartyAiOrderType.RecruitFromTemplate)
        {
            __result = (0, 0f);
            return;
        }

        // If troop conversion will convert recruited troops into template troops anyway, keep vanilla score.
        if (CampaignBehaviors.PartyAITroopRecruiter.IsTroopConversionAllowedForParty(mobileParty)
            && heroSettings.PartyTemplate != null)
        {
            return;
        }

        PartyComposition comp = Recruitment.GetPartyComposition(mobileParty.Party, heroSettings);

        var volunteerModel = Campaign.Current?.Models?.VolunteerModel;
        var wageModel = Campaign.Current?.Models?.PartyWageModel;
        if (volunteerModel is null || wageModel is null)
        {
            return;
        }

        int allowedCount = 0;
        int totalWage = 0;

        int maxSlotsPerNotable = (hero.MapFaction != settlement.MapFaction) ? 2 : 4;

        foreach (Hero notable in settlement.Notables)
        {
            if (notable is null || notable.VolunteerTypes is null || !notable.IsAlive)
            {
                continue;
            }

            int maxIndex = volunteerModel.MaximumIndexHeroCanRecruitFromHero(
                mobileParty.IsGarrison ? mobileParty.Party.Owner : mobileParty.LeaderHero,
                notable);

            for (int i = 0; i <= maxIndex && i < notable.VolunteerTypes.Length && i < maxSlotsPerNotable; i++)
            {
                CharacterObject troop = notable.VolunteerTypes[i];
                if (troop == null)
                {
                    continue;
                }

                if (Recruitment.ShouldRecruit(comp, heroSettings, troop, mobileParty.Party))
                {
                    allowedCount++;
                    totalWage += wageModel.GetCharacterWage(troop);
                }
            }
        }

        if (allowedCount > 0)
        {
            float avgWage = (float)totalWage / allowedCount;
            __result = (allowedCount, avgWage);
        }
        else
        {
            __result = (0, 0f);
        }
    }

    private static void FillSettlementsToVisitWithDistancesAsDaysPostfix(MobileParty mobileParty, IList listToFill)
    {
        // Vanilla only searches for nearby non-faction settlements when the average distance of the party's own
        // faction settlements in range is "large". Right at that threshold the candidate list flips every hour.
        // This postfix always adds nearby non-faction settlements for managed parties to prevent ping-ponging.
        if (mobileParty?.LeaderHero is null
            || listToFill is null
            || Campaign.Current is null
            || SubModule.PartySettingsManager is null
            || IsSuitableMethod is null
            || GetNavigationMethod is null
            || SettlementField is null
            || SettlementNavigationDataCtor is null
            || !SubModule.PartySettingsManager.IsHeroManageable(mobileParty.LeaderHero))
        {
            return;
        }

        if (mobileParty.Army is not null && mobileParty.Army.LeaderParty != mobileParty)
        {
            return;
        }

        var existing = new HashSet<Settlement>();
        foreach (object o in listToFill)
        {
            if (o is not null && SettlementField.GetValue(o) is Settlement existingSettlement)
            {
                existing.Add(existingSettlement);
            }
        }

        float averageSpeed = Campaign.Current.EstimatedAverageLordPartySpeed;
        if (averageSpeed <= 0f)
        {
            return;
        }

        float radius = 0.5f * averageSpeed * (float)CampaignTime.HoursInDay;
        try
        {
            var search = Settlement.StartFindingLocatablesAroundPosition(mobileParty.Position.ToVec2(), radius);
            for (Settlement s = Settlement.FindNextLocatable(ref search); s != null; s = Settlement.FindNextLocatable(ref search))
            {
                if (s.IsCastle || s.MapFaction == mobileParty.MapFaction || existing.Contains(s))
                {
                    continue;
                }

                if (IsSuitableMethod.Invoke(null, [mobileParty, s]) is not true)
                {
                    continue;
                }

                var args = new object?[] { mobileParty, s, null, null, null, null };
                GetNavigationMethod.Invoke(null, args);
                if (args[2] is not MobileParty.NavigationType nav
                    || args[3] is not float dist
                    || args[4] is not bool isFromPort
                    || args[5] is not bool isTargetingPortBetter)
                {
                    continue;
                }

                if (nav == MobileParty.NavigationType.None || dist >= GetMaxDays(nav, averageSpeed))
                {
                    continue;
                }

                object? navData = SettlementNavigationDataCtor.Invoke(
                    [dist, s.GetHashCode(), s, nav, isFromPort, isTargetingPortBetter]);
                if (navData is not null)
                {
                    listToFill.Add(navData);
                    existing.Add(s);
                }
            }
        }
        catch (Exception ex) when (ex is KeyNotFoundException
            or TargetInvocationException
            or ArgumentException
            or TargetParameterCountException
            or MemberAccessException)
        {
            return;
        }
    }

    private static float GetMaxDays(MobileParty.NavigationType nav, float averageSpeed)
    {
        return Campaign.Current.GetAverageDistanceBetweenClosestTwoTownsWithNavigationType(nav) * 4f
            / (averageSpeed * (float)CampaignTime.HoursInDay);
    }
}