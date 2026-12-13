using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using Bannerlord.PartyAI.ViewModels.Components;
using Bannerlord.PartyAI.ViewModels.Dialogs;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade.View;

namespace Bannerlord.PartyAI.ViewModels.MenuItemVMs;

public class PartyAIControlsMenuPartyVM : ViewModel
{
    internal PartyBase? Party;
    internal Hero Leader;
    internal Settlement? Settlement;
    private readonly PartyAIControlsMenuVM _menu;
    private ImageIdentifierVM _visual = null!;
    private PartyAICompositionDisplayVM _partyComposition = null!;
    private ImageIdentifierVM _clanVisual = null!;
    private bool _isInspected;
    internal Army? Army => Party?.MobileParty?.Army;

    public PartyAIControlsMenuPartyVM(Hero? leader, PartyAIControlsMenuVM menu, Settlement? settlement = null)
    {
        Settlement = settlement;
        _menu = menu;
        // A null leader (ownerless settlement, clan without a leader)
        // falls back to the main hero so the panel can still open; the
        // settlement VM passes Hero.MainHero explicitly for that case.
        Leader = leader ?? Hero.MainHero;
        if (settlement != null)
        {
            Party = settlement.Town?.GarrisonParty?.Party;
        }
        else if (Leader.IsPartyLeader)
        {
            Party = Leader.PartyBelongedTo?.Party;
        }

        CharacterCode characterCode = CharacterCode.CreateFrom(Leader.CharacterObject);
        Visual = new CharacterImageIdentifierVM(characterCode);
        ClanVisual = new BannerImageIdentifierVM(Leader.Clan?.Banner, true);
        AllowEditComposition = true;
        AllowEditTemplate = true;
        EditCompositionHint = new(new TextObject("{=PAIQNUqwt4C}Edit"));
        ChangeTemplateHint = new(new TextObject("{=PAIXIv9UgAt}Change"));
        CopyPasteToggle = new(
            new TextObject(""),
            false,
            new TextObject(""),
            (bool status) =>
        {
            _menu.OnCopyPasteToggle(this, status);
        });
        RefreshValues();
    }

    internal virtual PartyAiEntitySettings Settings => SubModule.PartySettingsManager.Settings(Leader);

    [DataSourceProperty] public virtual string LeaderName => Leader.Name?.ToString() ?? string.Empty;
    [DataSourceProperty] public virtual bool ShowPortrait => true;
    [DataSourceProperty] public string TemplateName => Settings.PartyTemplate?.Name?.ToString() ?? new TextObject("{=PATZD6SvrZr}No Template").ToString();
    [DataSourceProperty] public bool IsInArmy => Army != null && !IsArmyLeader;
    [DataSourceProperty] public bool IsArmyLeader => Army?.LeaderParty?.LeaderHero != null && Army.LeaderParty.LeaderHero == Leader;
    [DataSourceProperty] public HintViewModel InArmyHint => new(Army?.Name ?? new TextObject(""));
    [DataSourceProperty] public HintViewModel ArmyLeaderHint => new(new TextObject("{=PAI8qha4sZa}This hero is an army leader. Orders given to their party will apply to their entire army."));
    [DataSourceProperty] public HintViewModel EditCompositionHint { get; set; }
    [DataSourceProperty] public HintViewModel ChangeTemplateHint { get; set; }
    [DataSourceProperty] public virtual bool CanShowLocationOfHero => Leader.IsActive || (Leader.IsPrisoner && Leader.CurrentSettlement != null);
    [DataSourceProperty] public virtual bool IsLordParty => true;
    [DataSourceProperty] public virtual bool CanEditOrders => IsLordParty && Party?.MobileParty != null;
    [DataSourceProperty] public virtual bool IsCaravan => false;
    [DataSourceProperty] public virtual bool IsSettlement => false;
    [DataSourceProperty] public bool AllowEditComposition { get; set; }
    [DataSourceProperty] public bool AllowEditTemplate { get; set; }
    [DataSourceProperty] public HintViewModel ShowOnMapHint => new(new TextObject("{=aGJYQOef}Show hero's location on map."));
    private bool PausedForFood => CanEditOrders && Settings.HasActiveOrder
        && Party?.MobileParty?.GetNumDaysForFoodToLast() <= 3;

    [DataSourceProperty] public virtual bool StatusNeedsAttention => PausedForFood || (CanEditOrders && !Settings.HasActiveOrder && Settings.FallbackRetryPending);
    [DataSourceProperty]
    public virtual HintViewModel StatusHint
    {
        get
        {
            var settings = Settings;
            var lines = new System.Collections.Generic.List<string> { ActiveOrder };
            if (settings.HasActiveOrder && (PausedForFood || Party?.MobileParty?.MapEvent != null))
            {
                lines.Add(OrderVerbalizer.GetCommandText(settings.Order).ToString());
            }
            if (settings.OrderQueue.Count > 0)
            {
                lines.Add(new TextObject("{=PAI_NEXT_ORDER}Next • {ORDER} ({COUNT} queued)")
                    .SetTextVariable("ORDER", OrderVerbalizer.GetCommandText(settings.OrderQueue[0]))
                    .SetTextVariable("COUNT", settings.OrderQueue.Count).ToString());
            }
            if (settings.FallbackOrder is { Behavior: not PartyAiOrderType.None } fallback)
            {
                lines.Add(new TextObject("{=PAI_FALLBACK_LINE}When idle • {ORDER}")
                    .SetTextVariable("ORDER", OrderVerbalizer.GetCommandText(fallback)).ToString());
            }
            return new(new TextObject("{=!}" + string.Join(System.Environment.NewLine, lines)));
        }
    }

    [DataSourceProperty]
    public virtual string ActiveOrder
    {
        get
        {
            if (Party == null) return new TextObject("{=PAI_NO_PARTY}Not leading a party").ToString();
            if (PausedForFood) return new TextObject("{=PAI_PAUSED_FOOD}Paused • 3 days of food or less").ToString();
            if (Party.MobileParty?.MapEvent != null) return new TextObject("{=PAI_BUSY}In battle").ToString();
            if (!Settings.HasActiveOrder && Settings.FallbackRetryPending)
                return new TextObject("{=PAI_FALLBACK_RETRY}Fallback target unavailable • retrying later").ToString();
            var order = Settings.Order;
            var status = OrderVerbalizer.GetStatusText(order);
            return order?.IsFallback == true
                ? new TextObject("{=PAI_FALLBACK_ACTIVE}Fallback • {ORDER}").SetTextVariable("ORDER", status).ToString()
                : status.ToString();
        }
    }

    [DataSourceProperty] public PartyAIOptionToggleVM CopyPasteToggle { get; set; }

    [DataSourceProperty]
    public virtual string PartySize => Party is null ? "—" : GameTexts.FindText("str_LEFT_over_RIGHT").SetTextVariable("LEFT", Party?.MobileParty?.MemberRoster?.TotalManCount ?? 0).SetTextVariable("RIGHT", Party?.MobileParty?.Party?.PartySizeLimit ?? 0).ToString();

    [DataSourceProperty]
    public HintViewModel ClanHint => new(Leader.Clan?.Name ?? new TextObject(""));

    [DataSourceProperty]
    public string OptionsText => new TextObject("{=PAIQnwbXcqc}Options").ToString();

    [DataSourceProperty]
    public HintViewModel ChangeHint => new(new TextObject("{=PAIXIv9UgAt}Change"));

    [DataSourceProperty]
    public ImageIdentifierVM Visual
    {
        get
        {
            return _visual;
        }
        set
        {
            if (value != _visual)
            {
                _visual = value;
                OnPropertyChangedWithValue(value, "Visual");
            }
        }
    }

    [DataSourceProperty]
    public ImageIdentifierVM ClanVisual
    {
        get
        {
            return _clanVisual;
        }
        set
        {
            if (value != _clanVisual)
            {
                _clanVisual = value;
                OnPropertyChangedWithValue(value, "ClanVisual");
            }
        }
    }


    [DataSourceProperty]
    public PartyAICompositionDisplayVM PartyComposition
    {
        get
        {
            return _partyComposition;
        }
        set
        {
            if (value != _partyComposition)
            {
                _partyComposition = value;
                OnPropertyChangedWithValue(value, "PartyComposition");
            }
        }
    }

    public void EditPartyComposition() => SubModule.InformationManager.ShowPartyCompositionInquiry(Settings, EditPartyCompositionCallback);

    public virtual void EditPartyOptions() => SubModule.InformationManager.ShowPartyOptionsInquiry(Settings, RefreshValues);

    public void EditPartyTemplate()
    {
        AssignTemplateModal.Show(
            Settings,
            onConfirm: () =>
            {
                OnPropertyChangedWithValue(TemplateName, "TemplateName");
                RefreshValues();
            });
    }

    public void OpenOrderQueue()
    {
        if (CanEditOrders) SubModule.InformationManager.ShowOrderQueueInquiry(Settings, RefreshValues);
    }

    private void EditPartyCompositionCallback(PartyComposition composition)
    {
        Settings.Composition = composition;
        RefreshValues();
    }

    public virtual void OpenEncyclopediaLink()
    {
        var encyclopediaManager = Campaign.Current?.EncyclopediaManager;
        if (Leader != null && encyclopediaManager?.GetPageOf(typeof(Hero)) is { } page && page.IsValidEncyclopediaItem(Leader))
        {
            encyclopediaManager.GoToLink(Leader.EncyclopediaLink);
        }
    }

    public virtual void ShowHeroOnMap()
    {
        if (Leader == null || Game.Current?.GameStateManager is null || MapScreen.Instance is null)
        {
            return;
        }

        // 1.3.9: Hero.GetCampaignPosition() returns CampaignVec2
        CampaignVec2 pos = Leader.GetCampaignPosition();

        Game.Current.GameStateManager.PopState();
        UISoundsHelper.PlayUISound("event:/ui/default");

        // MapScreen now expects CampaignVec2, so just pass it directly
        MapScreen.Instance.FastMoveCameraToPosition(pos);
    }

    public virtual void PartySizeBeginHint()
    {
        if (Party?.MobileParty != null)
        {
            _isInspected = Party.MobileParty.IsInspected;
            Party.MobileParty.IsInspected = true;
            InformationManager.ShowTooltip(typeof(MobileParty), new object[] { Party.MobileParty, false, true });
        }
    }

    public virtual void PartySizeEndHint()
    {
        if (Party?.MobileParty != null)
        {
            InformationManager.HideTooltip();
            Party.MobileParty.IsInspected = _isInspected;
        }
    }

    public override void RefreshValues()
    {
        base.RefreshValues();

        PartyComposition = new PartyAICompositionDisplayVM(Settings.Composition);

        OnPropertyChanged("TemplateName");
        OnPropertyChanged("ActiveOrder");
        OnPropertyChanged("StatusHint");
        OnPropertyChanged("StatusNeedsAttention");

        Visual.RefreshValues();
    }
}
