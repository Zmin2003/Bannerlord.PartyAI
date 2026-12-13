using Bannerlord.PartyAI.Models;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace Bannerlord.PartyAI.ViewModels.MenuItemVMs;

public sealed class PartyAIControlsMenuPlayerVM : PartyAIControlsMenuPartyVM
{
    public PartyAIControlsMenuPlayerVM(Hero leader, PartyAIControlsMenuVM menu)
        : base(leader, menu)
    {
    }

    [DataSourceProperty] public override bool CanEditOrders => false;
    [DataSourceProperty] public override bool CanShowLocationOfHero => false;

    [DataSourceProperty] public override HintViewModel StatusHint => new(new TextObject("{=PAI_AUTOMATION_LEVEL_HINT}Choose what happens automatically after this party enters a town or village. Full Auto also balances the template and equips party heroes from inventory."));

    [DataSourceProperty]
    public override string ActiveOrder
    {
        get
        {
            SettlementAutomationLevel level = Settings.SettlementAutomation;
            return level switch
            {
                SettlementAutomationLevel.Off => new TextObject("{=PAI_AUTOMATION_OFF}Off").ToString(),
                SettlementAutomationLevel.Recruit => new TextObject("{=PAI_AUTOMATION_RECRUIT}Recruit").ToString(),
                SettlementAutomationLevel.RecruitAndUpgrade => new TextObject("{=PAI_AUTOMATION_UPGRADE}Recruit + Upgrade").ToString(),
                _ => new TextObject("{=PAI_AUTOMATION_FULL}Full Auto").ToString()
            };
        }
    }
}
