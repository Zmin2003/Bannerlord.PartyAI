using Bannerlord.PartyAI.CampaignBehaviors;
using Bannerlord.PartyAI.Patches;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels.MenuItemVMs;

public class PartyAIControlsMenuCaravanVM : PartyAIControlsMenuPartyVM
{
    public PartyAIControlsMenuCaravanVM(Hero leader, PartyAIControlsMenuVM menu) : base(leader, menu)
    {
    }

    private int Capital => Party?.MobileParty?.PartyTradeGold ?? 0;
    private bool LowCapital => Capital <= PartyAITroopRecruiter.CaravanTradeCapitalReserve;
    private bool UsingAlternateRoute => Settings.FilterSettlements && Party?.MobileParty is { } caravan
        && !CaravansCampaignBehaviorPatches.HasSafeAlternative(caravan, Settings);

    [DataSourceProperty] public override bool IsCaravan => true;
    [DataSourceProperty] public override bool IsLordParty => false;
    [DataSourceProperty] public override bool StatusNeedsAttention => LowCapital || UsingAlternateRoute;
    [DataSourceProperty] public override string LeaderName => Party?.Name?.ToString() ?? base.LeaderName;
    [DataSourceProperty] public override string ActiveOrder => new TextObject(LowCapital
        ? "{=PAI_TRADE_LOW}Low funds • {GOLD} denars"
        : UsingAlternateRoute ? "{=PAI_TRADE_ALT}Alternate route • {GOLD} denars"
        : "{=PAI_TRADE_FUNDS}Trade funds • {GOLD} denars").SetTextVariable("GOLD", Capital).ToString();

    [DataSourceProperty]
    public override HintViewModel StatusHint
    {
        get
        {
            var route = new TextObject(!Settings.FilterSettlements
                ? "{=PAI_ROUTE_ALL}All non-hostile towns outside sieges are eligible."
                : UsingAlternateRoute ? "{=PAI_ROUTE_ALT}No other listed town is safe. Other safe towns are temporarily allowed."
                : "{=PAI_ROUTE_LIST}Trading is restricted to safe towns on the list.");
            return new(new TextObject("{=PAI_TRADE_HINT}{ROUTE} Recruitment and conversion reserve {RESERVE} denars.")
                .SetTextVariable("ROUTE", route).SetTextVariable("RESERVE", PartyAITroopRecruiter.CaravanTradeCapitalReserve));
        }
    }

    public override void EditPartyOptions() => SubModule.InformationManager.ShowCaravanOptionsInquiry(Settings, RefreshValues);
}
