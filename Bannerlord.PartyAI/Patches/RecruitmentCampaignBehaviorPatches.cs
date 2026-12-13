using Bannerlord.PartyAI.Domain;
using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using HarmonyLib;
using HarmonyLib.BUTR.Extensions;
using HarmonyLib.PatchBuilder;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using static TaleWorlds.CampaignSystem.CampaignBehaviors.RecruitmentCampaignBehavior;

namespace Bannerlord.PartyAI.Patches;

internal class RecruitmentCampaignBehaviorPatches
{
    private static MethodInfo? GetRecruitVolunteerFromIndividualMethod;

    public static void Apply(Harmony harmony)
    {
        // If the game renamed the method, skip these patches instead of
        // throwing during module load; RecruitEligibleVolunteers guards
        // the null handle and simply recruits nothing.
        GetRecruitVolunteerFromIndividualMethod = AccessTools2.Method(
            typeof(RecruitmentCampaignBehavior),
            "GetRecruitVolunteerFromIndividual");
        if (GetRecruitVolunteerFromIndividualMethod is null)
        {
            TaleWorlds.Library.Debug.Print("[PartyAI] Skipping recruitment patches: RecruitmentCampaignBehavior.GetRecruitVolunteerFromIndividual not found.");
            return;
        }

        harmony.Patch<RecruitmentCampaignBehavior>()
            .Method("ApplyInternal")
                .Prefix(ApplyInternalPrefix)
            .Method("RecruitVolunteersFromNotable")
                .Prefix(RecruitVolunteersFromNotablePrefix);
    }

    private static bool ApplyInternalPrefix(MobileParty side1Party, Settlement settlement, Hero individual, CharacterObject troop, int number, int bitCode, RecruitingDetail detail)
    {
        if (SubModule.PartySettingsManager is null
            || side1Party?.Party is null
            || troop is null
            || !SubModule.PartySettingsManager.IsManageable(side1Party.LeaderHero))
        {
            return true;
        }

        PartyAiEntitySettings heroSettings = SubModule.PartySettingsManager.Settings(side1Party.LeaderHero);

        if (!heroSettings.AllowRecruitment)
        {
            return false;
        }

        // Vanilla batch recruitment can bypass RecruitEligibleVolunteers.
        if (side1Party.IsCaravan)
        {
            var model = Campaign.Current?.Models?.PartyWageModel;
            if (model == null || side1Party.LeaderHero == null
                || !CaravanBudget.CanSpend(side1Party.PartyTradeGold,
                    model.GetTroopRecruitmentCost(troop, side1Party.LeaderHero).RoundedResultNumber, number))
                return false;
        }

        PartyComposition comp = Recruitment.GetPartyComposition(side1Party.Party, heroSettings);
        return Recruitment.ShouldRecruit(comp, heroSettings, troop, side1Party.Party,
            allowConversionFallback: true);
    }

    private static bool RecruitVolunteersFromNotablePrefix(
        RecruitmentCampaignBehavior __instance,
        MobileParty mobileParty,
        Settlement settlement)
    {
        if (SubModule.PartySettingsManager is null
            || mobileParty?.Party is null
            || settlement is null)
        {
            return true;
        }

        var hero = mobileParty.LeaderHero;
        if (hero is null || !SubModule.PartySettingsManager.IsManageable(hero))
        {
            return true;
        }

        var settings = SubModule.PartySettingsManager.Settings(hero);
        if (settings.Order?.Behavior != PartyAiOrderType.RecruitFromTemplate)
        {
            return true;
        }

        var missingMembers = mobileParty.Party.PartySizeLimit - mobileParty.Party.NumberOfAllMembers;
        if (missingMembers <= 0)
        {
            return true;
        }

        RecruitEligibleVolunteers(__instance, mobileParty, settlement, settings);

        return false;
    }

    internal static int RecruitEligibleVolunteers(
        RecruitmentCampaignBehavior behavior,
        MobileParty mobileParty,
        Settlement settlement,
        PartyAiEntitySettings settings)
    {
        if (behavior is null
            || mobileParty?.Party is null
            || settlement is null
            || settings is null
            || !settings.AllowRecruitment)
        {
            return 0;
        }

        int freeSlots = mobileParty.Party.PartySizeLimit - mobileParty.Party.NumberOfAllMembers;
        if (freeSlots <= 0)
        {
            return 0;
        }

        PartyComposition composition = Recruitment.GetPartyComposition(mobileParty.Party, settings);
        List<NotableVolunteer> volunteers = Recruitment
            .CollectEligibleVolunteers(mobileParty, settlement, settings, composition)
            .OrderByDescending(volunteer => Recruitment.GetRecruitmentPriority(composition, settings, volunteer.Troop))
            .ToList();

        int recruited = 0;
        foreach (NotableVolunteer volunteer in volunteers)
        {
            if (recruited >= freeSlots
                || mobileParty.Party.NumberOfAllMembers >= mobileParty.Party.PartySizeLimit)
            {
                break;
            }

            if (volunteer.Notable?.VolunteerTypes is null
                || volunteer.Index < 0
                || volunteer.Index >= volunteer.Notable.VolunteerTypes.Length
                || volunteer.Notable.VolunteerTypes[volunteer.Index] != volunteer.Troop)
            {
                continue;
            }

            PartyComposition currentComposition = Recruitment.GetPartyComposition(
                mobileParty.Party,
                settings);
            if (!Recruitment.CanAffordVolunteer(mobileParty, volunteer.Troop)
                || !Recruitment.ShouldRecruit(
                    currentComposition,
                    settings,
                    volunteer.Troop,
                    mobileParty.Party,
                    allowConversionFallback: true))
            {
                continue;
            }

            int partySizeBefore = mobileParty.Party.NumberOfAllMembers;
            if (GetRecruitVolunteerFromIndividualMethod is null)
            {
                return recruited;
            }

            try
            {
                GetRecruitVolunteerFromIndividualMethod.Invoke(
                    behavior,
                    [mobileParty, volunteer.Troop, volunteer.Notable, volunteer.Index]);
            }
            catch (Exception)
            {
                // A renamed signature or a failure inside the vanilla
                // method must not break the settlement-automation tick.
                return recruited;
            }
            recruited += Math.Max(
                0,
                mobileParty.Party.NumberOfAllMembers - partySizeBefore);
        }

        return recruited;
    }

}
