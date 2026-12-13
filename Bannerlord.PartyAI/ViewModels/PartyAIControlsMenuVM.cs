using Bannerlord.PartyAI.ViewModels.Components;
using Bannerlord.PartyAI.ViewModels.Dialogs;
using Bannerlord.PartyAI.ViewModels.Dropdowns;
using Bannerlord.PartyAI.ViewModels.MenuItemVMs;
using Helpers;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement.Categories;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using static Bannerlord.PartyAI.ViewModels.Dropdowns.PartyAISortDropdownVM;

namespace Bannerlord.PartyAI.ViewModels;

public class PartyAIControlsMenuVM : ViewModel
{
    private MBBindingList<PartyAIControlsMenuPartyVM> _partyList = null!;
    private HintViewModel _createClanPartyHint = null!;
    private bool _canCreateNewParty;
    private HintViewModel _showAllHeroesHint = null!;
    private bool _showAllHeroes;
    private PartyAIControlsMenuPartyVM? _sourceRow;
    private CopyPaste? _clipboard;
    private static bool _descending;
    private string _selectionStatusText = string.Empty;

    public PartyAIControlsMenuVM()
    {
        PartyList = new MBBindingList<PartyAIControlsMenuPartyVM>();
        CreateClanPartyHint = new HintViewModel();
        ShowAllHeroesHint = new HintViewModel(new TextObject("{=PAIqJ0819Nl}Show all heroes that can lead parties. Useful for assigning settings for any potential hero that might be a leader."));
        SortController = new PartyAISortDropdownVM(OnSortChanged);
        SortText = new TextObject("{=PAIuPlFS64X}Sort").ToString();
        SelectAllToggle = new(new TextObject(""), false, new TextObject(""), SelectAll);
        SelectAllToggle.IsDisabled = true;

        RefreshPartyList();
    }

    [DataSourceProperty]
    public bool EnablePartyList => PartyList.Count > 0;

    [DataSourceProperty]
    public bool ShowEmptyState => !EnablePartyList;

    [DataSourceProperty]
    public bool ShowAllHeroes
    {
        get
        {
            return _showAllHeroes;
        }
        set
        {
            if (value != _showAllHeroes)
            {
                _showAllHeroes = value;
                OnPropertyChangedWithValue(value, "ShowAllHeroes");
                RefreshPartyList();
            }
        }
    }

    [DataSourceProperty] public PartyAISortDropdownVM SortController { get; private set; }
    [DataSourceProperty] public string SortDirectionText => new TextObject(_descending ? "{=PAIdc8T9Up8}Desc" : "{=PAI4pLNfNa1}Asc").ToString();
    [DataSourceProperty] public PartyAIOptionToggleVM SelectAllToggle { get; set; }

    [DataSourceProperty] public string SortText { get; private set; }
    [DataSourceProperty] public bool AllowCopy { get; private set; }
    [DataSourceProperty] public bool AllowPaste { get; private set; }
    [DataSourceProperty] public bool CanCancelCopy { get; private set; }
    [DataSourceProperty] public string CopyText => new TextObject("{=PAI_UI_COPY}Copy").ToString();
    [DataSourceProperty] public string PasteText => new TextObject("{=PAI_UI_PASTE}Paste").ToString();
    [DataSourceProperty] public string CancelCopyText => GameTexts.FindText("str_cancel").ToString();
    [DataSourceProperty] public string SelectAllText => new TextObject("{=PAI_UI_SELECT_ALL}All").ToString();
    [DataSourceProperty] public string EmptyStateTitle => new TextObject("{=PAI_UI_EMPTY_TITLE}No manageable parties or garrisons").ToString();
    [DataSourceProperty] public string EmptyStateText => new TextObject("{=PAI_UI_EMPTY_TEXT}Create a clan party, enable caravan management, or enable garrison management to manage it here.").ToString();
    [DataSourceProperty] public string NameColumnText => new TextObject("{=PAI_UI_COLUMN_NAME}Party / Garrison").ToString();
    [DataSourceProperty] public string StrengthColumnText => new TextObject("{=PAI_UI_COLUMN_STRENGTH}Troops").ToString();
    [DataSourceProperty] public string CompositionColumnText => new TextObject("{=PAI_UI_COLUMN_COMPOSITION}Target composition").ToString();
    [DataSourceProperty] public string TemplateColumnText => new TextObject("{=PAI_UI_COLUMN_TEMPLATE}Template").ToString();
    [DataSourceProperty] public string StatusColumnText => new TextObject("{=PAI_UI_COLUMN_STATUS}Order / Status").ToString();

    [DataSourceProperty]
    public string SelectionStatusText
    {
        get => _selectionStatusText;
        private set
        {
            if (value != _selectionStatusText)
            {
                _selectionStatusText = value;
                OnPropertyChangedWithValue(value, nameof(SelectionStatusText));
            }
        }
    }

    [DataSourceProperty]
    public bool CanCreateNewParty
    {
        get
        {
            return _canCreateNewParty;
        }
        set
        {
            if (value != _canCreateNewParty)
            {
                _canCreateNewParty = value;
                OnPropertyChangedWithValue(value, "CanCreateNewParty");
            }
        }
    }

    [DataSourceProperty] public HintViewModel CopyHint => new(new("{=PAIY2tmN6Vq}Copy settings from one party to another. Select the checkbox next to a party and press CTRL-C or this button."));
    [DataSourceProperty] public HintViewModel PasteHint => new(new("{=PAIlmndQPWI}Paste settings from one party to another. After copying, select the checkboxes next to all parties you want to paste to and press CTRL-V or this button."));
    [DataSourceProperty] public HintViewModel CancelCopyHint => new(new("{=PAImg9cMpVB}Cancel Copy/Paste operation"));

    [DataSourceProperty]
    public string MainHeadingText => new TextObject("{=PAIe2AmH8ga}Party AI Controls").ToString();

    [DataSourceProperty]
    public string CreateTemplateText => new TextObject("{=PAIVTBDYD5s}Create Template").ToString();

    [DataSourceProperty]
    public string DeletePartyTemplateText => new TextObject("{=PAR1D0VvXKZ}Delete Template").ToString();

    [DataSourceProperty]
    public string FineTunePartyTemplateText => new TextObject("{=PAIwK2enPSp}Fine Tune Template").ToString();

    [DataSourceProperty]
    public HintViewModel FineTunePartyTemplateHint => new(new TextObject("{=PAIzjCcuvQw}Select which troops along the upgrade paths you've chosen to be included in the party template. The topmost troop in the list will be the portrait next to the template."));

    [DataSourceProperty]
    public string ModOptionsText => new TextObject("{=PAIyBVEFgXu}Mod Options").ToString();

    [DataSourceProperty]
    public string CreateClanPartyText => GameTexts.FindText("str_clan_create_new_party").ToString();

    [DataSourceProperty]
    public string EditDefaultSettingsText => new TextObject("{=PAI34RDUeMT}Default Settings").ToString();

    [DataSourceProperty]
    public string DoneText => GameTexts.FindText("str_done").ToString();

    [DataSourceProperty]
    public string ShowAllHeroesText => new TextObject("{=PAIlKT8heH9}Show All Heroes").ToString();

    [DataSourceProperty]
    public MBBindingList<PartyAIControlsMenuPartyVM> PartyList
    {
        get
        {
            return _partyList;
        }
        set
        {
            if (value != _partyList)
            {
                _partyList = value;
                OnPropertyChangedWithValue(value, "PartyList");
            }
        }
    }

    [DataSourceProperty]
    public HintViewModel CreateClanPartyHint
    {
        get
        {
            return _createClanPartyHint;
        }
        set
        {
            if (value != _createClanPartyHint)
            {
                _createClanPartyHint = value;
                OnPropertyChangedWithValue(value, "CreateClanPartyHint");
            }
        }
    }

    [DataSourceProperty]
    public HintViewModel ShowAllHeroesHint
    {
        get
        {
            return _showAllHeroesHint;
        }
        set
        {
            if (value != _showAllHeroesHint)
            {
                _showAllHeroesHint = value;
                OnPropertyChangedWithValue(value, "ShowAllHeroesHint");
            }
        }
    }

    public void ExecuteDone()
    {
        GameStateManager.Current.PopState();
    }

    public void CreatePartyTemplate() => NewTemplateModal.Show();

    public void DeletePartyTemplate() => DeleteTemplateModal.Show(onConfirm: RefreshPartyList);

    public void FineTunePartyTemplate() => FineTuneTemplateModal.Show();

    public void OpenModOptions() => SubModule.InformationManager.ShowModOptionsInquiry(RefreshPartyList);

    public void EditDefaultSettings() => SubModule.InformationManager.ShowDefaultSettingsInquiry();

    private void OnNewPartySelectionOver()
    {
        RefreshPartyList();
    }

    public void CreateClanParty()
    {
        new ClanPartiesVM(() => { }, new Action<Hero>(CreateClanPartyCallback), new Action(OnNewPartySelectionOver), (i) => { }).ExecuteCreateNewParty();
    }

    private void CreateClanPartyCallback(Hero hero)
    {
        PartyScreenHelper.OpenScreenAsCreateClanPartyForHero(hero);
    }

    public static void GetManageableHeroes(List<Hero> list, bool clanOnly, bool showAll)
    {
        if (Hero.MainHero?.PartyBelongedTo is not null && Hero.MainHero.IsPartyLeader)
        {
            list.Add(Hero.MainHero);
        }

        var manager = SubModule.PartySettingsManager;
        if (manager is null)
            return;

        foreach (Hero hero in Hero.AllAliveHeroes)
        {
            if (hero == null || hero == Hero.MainHero
                || (clanOnly && hero.Clan != Clan.PlayerClan && hero.CompanionOf != Clan.PlayerClan))
                continue;

            // Existing caravan leaders remain visible even when temporarily ineligible to form a party.
            if (manager.IsCaravanManageable(hero)
                || (hero.CanLeadParty() && manager.IsHeroManageable(hero)
                    && (showAll || (hero.PartyBelongedTo != null && hero.IsPartyLeader))))
                list.Add(hero);
        }
    }

    private void GetManageablePartyVMs(MBBindingList<PartyAIControlsMenuPartyVM> list, bool clanOnly)
    {
        List<Hero> heroes = new();
        GetManageableHeroes(heroes, clanOnly, ShowAllHeroes);
        foreach (Hero hero in heroes)
        {
            if (hero == Hero.MainHero)
            {
                list.Add(new PartyAIControlsMenuPlayerVM(hero, this));
            }
            else if (SubModule.PartySettingsManager.IsLeadingCaravan(hero))
            {
                list.Add(new PartyAIControlsMenuCaravanVM(hero, this));
            }
            else
            {
                list.Add(new PartyAIControlsMenuPartyVM(hero, this));
            }
        }
        foreach (Settlement settlement in Settlement.All)
        {
            if (SubModule.PartySettingsManager.IsGarrisonManageable(settlement)
                && settlement.Town?.GarrisonParty?.Party != null)
            {
                list.Add(new PartyAIControlsMenuSettlementVM(settlement, this));
            }
        }
    }

    public void RefreshPartyList()
    {
        PartyList.Clear();

        GetManageablePartyVMs(PartyList, false);

        OnSortChanged(SortType);

        ClanPartiesVM stockVM = new(() => { }, _ => { }, () => { }, (i) => { });
        CanCreateNewParty = stockVM.CanCreateNewParty;
        CreateClanPartyHint.HintText = stockVM.CreateNewPartyActionHint?.HintText ?? new TextObject("");

        OnPropertyChanged("EnablePartyList");
        OnPropertyChanged("ShowEmptyState");
        OnPropertyChanged("PartyList");

        CancelCopy();
    }

    public void ToggleSortDirection()
    {
        _descending = !_descending;
        OnPropertyChanged(nameof(SortDirectionText));
        OnSortChanged(SortType);
    }

    private void OnSortChanged(PartySortType sortType)
    {
        // Start from a stable tie-breaker so toggling direction twice restores the original order.
        var rows = PartyList.OrderBy(p => p.LeaderName).ThenBy(p => p.Settlement?.StringId ?? p.Leader?.StringId);
        List<PartyAIControlsMenuPartyVM> newParties;

        switch (sortType)
        {
            case PartySortType.Attention:
                newParties = rows.OrderByDescending(p => p.StatusNeedsAttention).ToList();
                break;
            case PartySortType.Clan:
                newParties = rows
                    .OrderByDescending(p => p.Leader?.Clan?.Equals(Clan.PlayerClan) == true)
                    .ThenByDescending(p => p.Leader?.Clan?.Tier ?? 0)
                    .ThenByDescending(p => p.Leader?.IsClanLeader == true)
                    .ToList();
                break;
            case PartySortType.Army:
                newParties = rows.OrderByDescending(p => p.Army != null).ThenBy(p => p.Army?.Name?.ToString() ?? String.Empty).ThenByDescending(p => p.IsArmyLeader).ToList();
                break;
            case PartySortType.Alphabetical:
                newParties = rows.ToList();
                break;
            case PartySortType.Troops:
                newParties = rows.OrderBy(p => p.Party?.NumberOfAllMembers).ToList();
                break;
            case PartySortType.Type:
                newParties = rows.OrderByDescending(p => p.IsLordParty).ThenByDescending(p => p.IsCaravan).ThenByDescending(p => p.IsSettlement).ToList();
                break;
            case PartySortType.Template:
                newParties = rows.OrderBy(p => p.Settings.PartyTemplate?.Name).ToList();
                break;
            default:
                return;
        }
        if (_descending)
        {
            newParties.Reverse();
        }

        PartyList.Clear();
        foreach (PartyAIControlsMenuPartyVM party in newParties)
        {
            PartyList.Add(party);
        }

        OnPropertyChanged("PartyList");
        RefreshValues();
    }

    private static bool SameKind(PartyAIControlsMenuPartyVM a, PartyAIControlsMenuPartyVM b)
        => a.IsLordParty == b.IsLordParty && a.IsCaravan == b.IsCaravan && a.IsSettlement == b.IsSettlement;

    internal void OnCopyPasteToggle(PartyAIControlsMenuPartyVM vm, bool selected)
    {
        if (vm.CopyPasteToggle.IsDisabled)
        {
            vm.CopyPasteToggle.SetSelectedSilently(false);
            return;
        }
        if (_clipboard == null)
        {
            if (!selected) { CancelCopy(); return; }
            _sourceRow = vm;
            foreach (var row in PartyList)
            {
                row.CopyPasteToggle.IsDisabled = row != vm;
            }
        }
        RefreshSelection();
    }

    public void Copy()
    {
        if (!AllowCopy || _sourceRow is not { } source || _clipboard != null) return;
        bool canCopyOrders = source.CanEditOrders && PartyList.Any(p => p != source && p.CanEditOrders);
        CopyPaste.Choose(source.Settings, canCopyOrders, clipboard =>
        {
            if (_sourceRow != source) return;
            _clipboard = clipboard;
            foreach (var row in PartyList)
            {
                row.CopyPasteToggle.SetSelectedSilently(false);
                row.CopyPasteToggle.IsDisabled = row == source || !SameKind(row, source)
                    || !clipboard.CanPasteTo(row.Settings, row.CanEditOrders);
            }
            RefreshSelection();
        });
    }

    public void Paste()
    {
        if (_clipboard == null || !AllowPaste || _sourceRow == null) return;
        foreach (var target in PartyList)
        {
            if (target.CopyPasteToggle.IsSelected && !target.CopyPasteToggle.IsDisabled
                && target != _sourceRow && SameKind(target, _sourceRow))
            {
                _clipboard.Apply(target.Settings, target.CanEditOrders);
            }
        }
        CancelCopy();
        OnSortChanged(SortType);
    }

    public void CancelCopy()
    {
        _clipboard = null;
        _sourceRow = null;
        bool hasLordPair = PartyList.Count(p => p.IsLordParty) > 1;
        bool hasCaravanPair = PartyList.Count(p => p.IsCaravan) > 1;
        bool hasGarrisonPair = PartyList.Count(p => p.IsSettlement) > 1;
        foreach (var row in PartyList)
        {
            row.CopyPasteToggle.SetSelectedSilently(false);
            row.CopyPasteToggle.IsDisabled = !(row.IsLordParty ? hasLordPair : row.IsCaravan ? hasCaravanPair : hasGarrisonPair);
        }
        RefreshSelection();
    }

    private void SelectAll(bool selected)
    {
        if (_clipboard == null) return;
        foreach (var row in PartyList)
        {
            if (!row.CopyPasteToggle.IsDisabled) row.CopyPasteToggle.SetSelectedSilently(selected);
        }
        RefreshSelection();
    }

    private void RefreshSelection()
    {
        int available = PartyList.Count(p => !p.CopyPasteToggle.IsDisabled);
        int selected = PartyList.Count(p => !p.CopyPasteToggle.IsDisabled && p.CopyPasteToggle.IsSelected);
        AllowCopy = _clipboard == null && _sourceRow != null;
        AllowPaste = _clipboard != null && selected > 0;
        CanCancelCopy = _sourceRow != null;
        SelectAllToggle.IsDisabled = _clipboard == null || available == 0;
        SelectAllToggle.SetSelectedSilently(_clipboard != null && selected > 0 && selected == available);
        OnPropertyChanged(nameof(AllowCopy));
        OnPropertyChanged(nameof(AllowPaste));
        OnPropertyChanged(nameof(CanCancelCopy));

        if (available == 0)
        {
            SelectionStatusText = EnablePartyList
                ? new TextObject("{=PAI_NO_COPY_TARGET}No compatible destination. Copy requires two rows of the same type.").ToString()
                : string.Empty;
            return;
        }
        if (_clipboard == null)
        {
            SelectionStatusText = _sourceRow == null
                ? new TextObject("{=PAI_UI_COPY_IDLE}Select one row to copy its settings.").ToString()
                : new TextObject("{=PAI_UI_COPY_READY}One source selected. Copy to continue.").ToString();
            return;
        }
        SelectionStatusText = new TextObject(selected == 0
            ? "{=PAI_UI_PASTE_IDLE}Copied from {SOURCE}. Select one or more compatible targets."
            : "{=PAI_UI_PASTE_READY}Copied from {SOURCE}. {COUNT} selected.")
            .SetTextVariable("SOURCE", _sourceRow?.LeaderName ?? string.Empty)
            .SetTextVariable("COUNT", selected)
            .ToString();
    }

    public override void RefreshValues()
    {
        base.RefreshValues();

        foreach (PartyAIControlsMenuPartyVM item in _partyList)
        {
            item.RefreshValues();
        }
    }
}
