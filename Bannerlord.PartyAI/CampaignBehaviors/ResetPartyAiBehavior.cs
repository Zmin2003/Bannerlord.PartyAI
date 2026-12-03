using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace Bannerlord.PartyAI.CampaignBehaviors;

internal class ResetPartyAiBehavior : CampaignBehaviorBase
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
        if (party is null
            || party.LeaderHero is not Hero hero
            || SubModule.PartySettingsManager is null
            || !SubModule.PartySettingsManager.IsHeroManageable(hero))
        {
            return;
        }

        var settings = SubModule.PartySettingsManager.Settings(hero);
        if (settings.HasActiveOrder && party.Ai is not null)
        {
            // It's most likely unncessary
            party.Ai.RethinkAtNextHourlyTick = true;
            party.Ai.SetDoNotMakeNewDecisions(false);
        }
    }
}
