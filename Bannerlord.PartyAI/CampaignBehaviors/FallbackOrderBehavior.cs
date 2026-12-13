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

        SubModule.PartySettingsManager.Settings(hero).TryStartFallback();
    }
}
