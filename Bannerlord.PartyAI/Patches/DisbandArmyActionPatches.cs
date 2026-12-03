using HarmonyLib;
using HarmonyLib.PatchBuilder;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;

namespace Bannerlord.PartyAI.Patches;

internal class DisbandArmyActionPatches
{
    public static void Apply(Harmony harmony)
    {
        harmony.Patch()
            .Method(() => DisbandArmyAction.ApplyByUnknownReason(null))
                .Prefix(ApplyByUnknownReasonPrefix);
    }

    private static bool ApplyByUnknownReasonPrefix(Army army)
    {
        Hero? leaderHero = army?.LeaderParty?.LeaderHero;
        // Prevent disbanding managed parties' armies for lacking vanilla AI objectives while executing a mod order.
        if (SubModule.PartySettingsManager is not null
            && SubModule.PartySettingsManager.IsHeroManageable(leaderHero)
            && SubModule.PartySettingsManager.HasActiveOrder(leaderHero))
        {
            return false;
        }

        return true;
    }
}
