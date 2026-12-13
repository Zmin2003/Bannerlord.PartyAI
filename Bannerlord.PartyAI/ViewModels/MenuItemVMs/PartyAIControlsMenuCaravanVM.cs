using Bannerlord.PartyAI.Domain;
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
    private int? EstimatedPayout => Party?.MobileParty is { IsActive: true, IsCaravan: true } caravan
        ? Campaign.Current?.Models?.ClanFinanceModel?.CalculateOwnerIncomeFromCaravan(caravan) : null;
    private bool LowCapital => Capital <= CaravanBudget.Reserve;
    private bool UsingAlternateRoute => Settings.FilterSettlements && Party?.MobileParty is { } caravan
        && !CaravansCampaignBehaviorPatches.HasSafeAlternative(caravan, Settings);

    [DataSourceProperty] public override bool IsCaravan => true;
    [DataSourceProperty] public override bool IsLordParty => false;
    [DataSourceProperty] public override bool StatusNeedsAttention => LowCapital || UsingAlternateRoute;
    [DataSourceProperty] public override string LeaderName => Party?.Name?.ToString() ?? base.LeaderName;
    [DataSourceProperty]
    public override string ActiveOrder
    {
        get
        {
            if (!LowCapital && !UsingAlternateRoute && EstimatedPayout is int payout)
                return new TextObject("{=PAI_TRADE_REPORT}Funds {GOLD} • Est. payout {INCOME}")
                    .SetTextVariable("GOLD", Capital).SetTextVariable("INCOME", payout).ToString();

            return new TextObject(LowCapital
                ? "{=PAI_TRADE_LOW}Low funds • {GOLD} denars"
                : UsingAlternateRoute ? "{=PAI_TRADE_ALT}Alternate route • {GOLD} denars"
                : "{=PAI_TRADE_FUNDS}Trade funds • {GOLD} denars").SetTextVariable("GOLD", Capital).ToString();
        }
    }

    [DataSourceProperty]
    public override HintViewModel StatusHint
    {
        get
        {
            var route = new TextObject(!Settings.FilterSettlements
                ? "{=PAI_ROUTE_ALL}All non-hostile towns outside sieges are eligible."
                : UsingAlternateRoute ? "{=PAI_ROUTE_ALT}No other listed safe town is eligible. Other safe towns are temporarily allowed."
                : "{=PAI_ROUTE_LIST}Trading is restricted to safe towns on the list.");
            var income = EstimatedPayout is int payout
                ? new TextObject("{=PAI_TRADE_PAYOUT}Estimated owner payout: {INCOME} denars. Actual payment depends on the daily settlement.").SetTextVariable("INCOME", payout)
                : new TextObject("{=PAI_TRADE_UNKNOWN}Payout estimate unavailable.");
            return new(new TextObject("{=PAI_TRADE_HINT}{PAYOUT} Trade funds: {GOLD}. Available for recruitment, upgrades and conversion: {AVAILABLE} after reserving {RESERVE}. {ROUTE}")
                .SetTextVariable("PAYOUT", income).SetTextVariable("GOLD", Capital)
                .SetTextVariable("AVAILABLE", CaravanBudget.Spendable(Capital))
                .SetTextVariable("RESERVE", CaravanBudget.Reserve).SetTextVariable("ROUTE", route));
        }
    }

    public override void EditPartyOptions() => SubModule.InformationManager.ShowCaravanOptionsInquiry(Settings, RefreshValues);
}
