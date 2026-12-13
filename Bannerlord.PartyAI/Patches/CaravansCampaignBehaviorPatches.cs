using Bannerlord.PartyAI.Models;
using HarmonyLib;
using HarmonyLib.PatchBuilder;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace Bannerlord.PartyAI.Patches;

internal class CaravansCampaignBehaviorPatches
{
    public static void Apply(Harmony harmony)
    {
        harmony.Patch<CaravansCampaignBehavior>()
            .Method("GetTradeScoreForTown")
                .Postfix(GetTradeScoreForTownPostfix);
    }

    private static void GetTradeScoreForTownPostfix(ref float __result, MobileParty caravanParty, Town town, CampaignTime lastHomeVisitTimeOfCaravan, float caravanFullness, bool distanceCut)
    {
        if (SubModule.PartySettingsManager is null
            || caravanParty?.IsCaravan != true || caravanParty.LeaderHero is not Hero leader
            || leader.PartyBelongedTo != caravanParty
            || town?.Settlement is not Settlement settlement
            || !SubModule.PartySettingsManager.IsCaravanManageable(leader))
        {
            return;
        }

        // Strongly steer managed player caravans away from besieged or hostile towns.
        if (IsUnsafeForCaravan(caravanParty, settlement))
        {
            __result = -1f;
            return;
        }

        PartyAiEntitySettings settings = SubModule.PartySettingsManager.Settings(leader);
        if (!settings.FilterSettlements
            || settings.FilteredSettlements is null
            || settings.FilteredSettlements.Count == 0)
        {
            return;
        }

        if (settings.FilteredSettlements.Contains(settlement))
        {
            return;
        }

        // Only enforce the whitelist if at least one OTHER filtered town is currently safe;
        // otherwise let the caravan route to safe towns instead of stalling in its current town.
        if (HasSafeAlternative(caravanParty, settings))
        {
            __result = -1f;
        }
    }

    internal static bool HasSafeAlternative(MobileParty caravanParty, PartyAiEntitySettings settings)
        => settings.FilteredSettlements?.Any(candidate =>
            candidate?.IsTown == true && candidate != caravanParty.CurrentSettlement
            && caravanParty.NavigationCapability != MobileParty.NavigationType.None
            && (caravanParty.HasLandNavigationCapability
                || (caravanParty.HasNavalNavigationCapability && candidate.HasPort))
            && !IsUnsafeForCaravan(caravanParty, candidate)) == true;

    internal static bool IsUnsafeForCaravan(MobileParty? caravanParty, Settlement settlement)
    {
        var faction = caravanParty?.MapFaction ?? Hero.MainHero?.MapFaction;
        return settlement.IsUnderSiege
            || (faction != null && settlement.MapFaction != null
                && FactionManager.IsAtWarAgainstFaction(faction, settlement.MapFaction));
    }
}
