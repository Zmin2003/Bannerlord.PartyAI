using Bannerlord.PartyAI.Models;
using Bannerlord.PartyAI.ViewModels.Components;
using Bannerlord.PartyAI.ViewModels.Dialogs;
using Bannerlord.PartyAI.Patches;
using Bannerlord.PartyAI.ViewModels.Dropdowns;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels.MenuOptionVMs;

public class PartyAICaravanOptionsVM : PartyOptionsVMBase
{
    private PartyAIOptionToggleVM _filterSettlementsToggle = null!;
    private string _filteredSettlementsCount = string.Empty;
    private HintViewModel _filteredSettlementsCountHint = new();
    private List<Settlement> _filteredSettlements;

    public PartyAICaravanOptionsVM(PartyAiEntitySettings settings, Action callback)
        : base(settings, callback)
    {
        if (Settings.Hero != null)
        {
            TitleText = new TextObject("{=PAIC76hjKpD}Edit Caravan Options for {HERO}'s party").SetTextVariable("HERO", Settings.Hero.Name?.ToString() ?? string.Empty).ToString();
        }
        else
        {
            TitleText = new TextObject("{=PAI2mEbIPHQ}Edit Caravan Options").ToString();
        }

        MaxTroopTierDropdown = new(settings.MaxTroopTier);
        AutomationLevelDropdown = new(settings.SettlementAutomation);

        FilterSettlementsToggle = new(new("{=PAI7L3x9T3p}Filter Trading Settlements"), settings.FilterSettlements, new("{=PAIRrqrDxYm}Prefer listed towns. If no other listed town is safe, allow other safe towns. Clearing the list disables the filter."));
        _filteredSettlements = settings.FilteredSettlements?.Where(s => s?.IsTown == true).Distinct().ToList() ?? new();

        RefreshValues();
    }

    [DataSourceProperty]
    public string FilterSettlementsText => new TextObject("{=PAIjkqd24XT} - Selected: ").ToString();

    [DataSourceProperty]
    public string FilteredSettlementsCount
    {
        get
        {
            return _filteredSettlementsCount;
        }
        set
        {
            if (value != _filteredSettlementsCount)
            {
                _filteredSettlementsCount = value;
                OnPropertyChangedWithValue(value, "FilteredSettlementsCount");
            }
        }
    }

    [DataSourceProperty]
    public HintViewModel FilteredSettlementsCountHint
    {
        get
        {
            return _filteredSettlementsCountHint;
        }
        set
        {
            if (value != _filteredSettlementsCountHint)
            {
                _filteredSettlementsCountHint = value;
                OnPropertyChangedWithValue(value, "FilteredSettlementsCountHint");
            }
        }
    }


    [DataSourceProperty]
    public PartyAIOptionToggleVM FilterSettlementsToggle
    {
        get
        {
            return _filterSettlementsToggle;
        }
        set
        {
            if (value != _filterSettlementsToggle)
            {
                _filterSettlementsToggle = value;
                OnPropertyChangedWithValue(value, "FilterSettlementsToggle");
            }
        }
    }

    [DataSourceProperty] public string AcceptText => new TextObject("{=bV75iwKa}Save").ToString();
    [DataSourceProperty] public string CancelText => GameTexts.FindText("str_cancel").ToString();
    [DataSourceProperty] public string TitleText { get; private set; }
    [DataSourceProperty] public PartyAIMaxTroopTierDropdownVM MaxTroopTierDropdown { get; private set; }
    [DataSourceProperty] public PartyAIAutomationLevelDropdownVM AutomationLevelDropdown { get; private set; }
    [DataSourceProperty] public string AutomationLevelText => new TextObject("{=PAI_AUTOMATION_LEVEL}Settlement Automation").ToString();
    [DataSourceProperty] public HintViewModel AutomationLevelHint => new(new TextObject("{=PAI_AUTOMATION_LEVEL_HINT}Choose what happens automatically after this party enters a town or village. Full Auto also balances the template and equips party heroes from inventory."));
    [DataSourceProperty] public string MaxTroopTierText => new TextObject("{=PAIn4UJJg3a}Max Troop Tier").ToString();
    [DataSourceProperty] public HintViewModel MaxTroopTierHint => new(new TextObject("{=PAIKeTFa2PX}Limits automatic troop upgrades. Existing higher-tier troops may be replaced during conversion."));

    public override void RefreshValues()
    {
        base.RefreshValues();
        string settlements = string.Join(
            Environment.NewLine,
            _filteredSettlements.Where(s => s is not null).Select(s => s.ToString()));
        FilteredSettlementsCountHint = new(new("{=!}" + settlements));

        FilteredSettlementsCount = _filteredSettlements.Count.ToString();
    }

    public void EditFilteredSettlements()
    {
        var caravan = Settings.Hero?.PartyBelongedTo;
        string title = new TextObject("{=PAIr1WS36dp}Settlements to Visit").ToString();
        List<Settlement> settlements = Settlement.All
            .Where(s => s is not null && s.IsTown)
            .OrderBy(s => s.Name?.ToString() ?? string.Empty)
            .ToList();
        List<InquiryElement> list = new();
        foreach (Settlement settlement in settlements)
        {
            var hint = new TextObject(settlement.IsUnderSiege
                ? "{=PAI_TOWN_SIEGE}Under siege. Avoided until the siege ends."
                : CaravansCampaignBehaviorPatches.IsUnsafeForCaravan(caravan, settlement)
                    ? "{=PAI_TOWN_ENEMY}Hostile town. Avoided while at war."
                    : "{=PAI_TOWN_OPEN}Not hostile or under siege. Eligible for trade.");
            list.Add(new InquiryElement(new SelectionItem(settlement, _filteredSettlements.Contains(settlement)),
                settlement.Name?.ToString() ?? string.Empty, new BannerImageIdentifier(settlement.MapFaction?.Banner, false),
                true, hint.ToString()));
        }
        if (list.Count == 0) return;
        MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(title, null, list, isExitShown: true, 0, list.Count,
          GameTexts.FindText("str_done").ToString(), GameTexts.FindText("str_cancel").ToString(), (List<InquiryElement> results) =>
          {
              if (results is null)
              {
                  return;
              }

              _filteredSettlements = results
                  .Select(result => (result?.Identifier as SelectionItem)?.Value)
                  .OfType<Settlement>()
                  .Distinct()
                  .ToList();
              FilterSettlementsToggle.IsSelected = _filteredSettlements.Count > 0;
              RefreshValues();
          }, null, null, true)
        );
    }

    protected override void ApplyToSettings()
    {
        Settings.MaxTroopTier = MaxTroopTierDropdown.SortOptions.SelectedItem?.Max ?? 0;
        Settings.SettlementAutomation = AutomationLevelDropdown.SortOptions.SelectedItem?.Level ?? Settings.SettlementAutomation;
        Settings.FilterSettlements = FilterSettlementsToggle.IsSelected && _filteredSettlements.Count > 0;
        Settings.FilteredSettlements = _filteredSettlements.ToList();
    }
}
