using Bannerlord.PartyAI.Domain.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace Bannerlord.PartyAI.CampaignBehaviors;

internal class FallbackOrderBehavior : CampaignBehaviorBase
{
    public override void RegisterEvents()
    {
        CampaignEvents.HourlyTickPartyEvent.AddNonSerializedListener(this, OnHourlyTickParty);
    }

    public override void SyncData(IDataStore dataStore)
    {
    }

    private void OnHourlyTickParty(MobileParty party)
    {
        var hero = party?.LeaderHero;
        if (party is null
            || SubModule.PartySettingsManager is null
            || !SubModule.PartySettingsManager.IsHeroManageable(hero))
        {
            return;
        }

        var settings = SubModule.PartySettingsManager.Settings(hero);
        var order = settings.Order;

        if (order is not null && order.Behavior != PartyAiOrderType.None)
        {
            return;
        }

        var fallbackOrder = settings.FallbackOrder;
        if (fallbackOrder is null
            || fallbackOrder.Behavior == PartyAiOrderType.None
            || party!.Army is not null)
        {
            return;
        }

        settings.SetOrder(fallbackOrder.Behavior, fallbackOrder.Target);
    }
}
