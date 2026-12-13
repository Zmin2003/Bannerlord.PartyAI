using Bannerlord.PartyAI.Models;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade.View;

namespace Bannerlord.PartyAI.ViewModels.MenuItemVMs;

public class PartyAIControlsMenuSettlementVM : PartyAIControlsMenuPartyVM
{
    private bool _isInspected = false;

    public PartyAIControlsMenuSettlementVM(Settlement settlement, PartyAIControlsMenuVM menu)
        : base(settlement?.OwnerClan?.Leader ?? Hero.MainHero, menu, settlement)
    {
        AllowEditComposition = Party is not null;
        AllowEditTemplate = Party is not null;
        CopyPasteToggle.IsDisabled = Party is null;
    }

    internal override PartyAiEntitySettings Settings => SubModule.PartySettingsManager.Settings(Settlement);

    [DataSourceProperty] public override string LeaderName => Settlement?.Name?.ToString() ?? Party?.Name?.ToString() ?? string.Empty;
    [DataSourceProperty] public override bool CanShowLocationOfHero => true;
    [DataSourceProperty] public override bool IsSettlement => true;
    [DataSourceProperty] public override bool IsLordParty => false;
    [DataSourceProperty] public override bool ShowPortrait => false;
    [DataSourceProperty] public int WallsLevel => Settlement?.Town?.GetWallLevel() ?? 1;
    [DataSourceProperty] public override string ActiveOrder => StatusNeedsAttention
        ? new TextObject("{=PAI_GARRISON_SIEGE}Under siege").ToString()
        : Settings.MaxTroopTier > 0
            ? new TextObject("{=PAI_GARRISON_TIER}Garrison • Tier limit {TIER}").SetTextVariable("TIER", Settings.MaxTroopTier).ToString()
            : new TextObject("{=PAI_GARRISON_MAX}Garrison • No tier limit").ToString();
    [DataSourceProperty] public override bool StatusNeedsAttention => Settlement?.IsUnderSiege == true;
    [DataSourceProperty] public override HintViewModel StatusHint => new(new TextObject("{=!}" + ActiveOrder));

    // Castles have no Town; hovering the walls row used to pass null
    // into the vanilla tooltip helper via Settlement!.Town!.
    [DataSourceProperty] public BasicTooltipViewModel WallsHint => Settlement?.Town is not Town town
        ? new BasicTooltipViewModel()
        : new(() => CampaignUIHelper.GetTownWallsTooltip(town));

    public override void EditPartyOptions()
    {
        SubModule.InformationManager.ShowGarrisonOptionsInquiry(Settings, RefreshValues);
    }

    public override void ShowHeroOnMap()
    {
        if (Settlement is null || Game.Current?.GameStateManager is null || MapScreen.Instance is null)
        {
            return;
        }

        Game.Current.GameStateManager.PopState();
        UISoundsHelper.PlayUISound("event:/ui/default");
        MapScreen.Instance.FastMoveCameraToPosition(Settlement.Position);
    }

    public override void OpenEncyclopediaLink()
    {
        var encyclopediaManager = Campaign.Current?.EncyclopediaManager;
        if (Settlement != null && encyclopediaManager?.GetPageOf(typeof(Settlement)) is { } page && page.IsValidEncyclopediaItem(Settlement))
        {
            encyclopediaManager.GoToLink(Settlement.EncyclopediaLink);
        }
    }

    public override void PartySizeBeginHint()
    {
        if (Settlement != null)
        {
            _isInspected = Settlement.IsInspected;
            Settlement.IsInspected = true;
            InformationManager.ShowTooltip(typeof(Settlement), Settlement, true);
        }
    }

    public override void PartySizeEndHint()
    {
        if (Settlement != null)
        {
            InformationManager.HideTooltip();
            Settlement.IsInspected = _isInspected;
        }
    }
}
