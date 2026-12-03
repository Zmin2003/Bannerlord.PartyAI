using HarmonyLib;
using HarmonyLib.PatchBuilder;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Bannerlord.PartyAI.Patches;

internal static class LeaveTroopsToSettlementActionPatch
{
    public static void Apply(Harmony harmony)
    {
        harmony.Patch<GarrisonTroopsCampaignBehavior>()
            .Method("TakeTroopsFromGarrison")
                .Prefix(TakeTroopsFromGarrisonPrefix);
    }

    private static bool TakeTroopsFromGarrisonPrefix(
        MobileParty mobileParty,
        Settlement settlement,
        int numberOfTroopsToTake,
        bool archersAreHighPriority)
    {
        if (mobileParty?.LeaderHero == null
            || SubModule.PartySettingsManager is null
            || !SubModule.PartySettingsManager.IsHeroManageable(mobileParty.LeaderHero))
        {
            return true;
        }

        var settings = SubModule.PartySettingsManager.Settings(mobileParty.LeaderHero);
        if (settings == null)
        {
            return true;
        }

        return settings.AllowTakeTroopsFromSettlement && settings.AllowRecruitment;
    }
}
