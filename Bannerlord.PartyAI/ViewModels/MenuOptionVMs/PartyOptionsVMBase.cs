using System;
using Bannerlord.PartyAI.Models;
using TaleWorlds.Library;
using Bannerlord.PartyAI.ViewModels.Components;
using Bannerlord.PartyAI.ViewModels.Dropdowns;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels.MenuOptionVMs;

/// <summary>
/// Shared accept/cancel flow for the party, caravan and garrison option dialogs.
/// Subclasses only implement how their controls are written back to settings;
/// closing the dialog is handled here so the three dialogs cannot drift apart.
/// The Prefab XML binds the Save/Cancel buttons to AcceptEditPartyOptions and
/// CancelEditPartyOptions by name; inherited public methods resolve the same way.
/// </summary>
public abstract class PartyOptionsVMBase : ViewModel
{
    protected PartyAiEntitySettings Settings { get; }

    private readonly Action _onClosePartyOptions;

    protected PartyOptionsVMBase(PartyAiEntitySettings settings, Action onClosePartyOptions)
    {
        Settings = settings;
        _onClosePartyOptions = onClosePartyOptions;
    }

    public void AcceptEditPartyOptions()
    {
        ApplyToSettings();
        _onClosePartyOptions?.Invoke();
    }

    public void CancelEditPartyOptions()
    {
        _onClosePartyOptions?.Invoke();
    }

    /// <summary>Writes the subclass's control values back into <see cref="Settings"/>.</summary>
    protected abstract void ApplyToSettings();
}

public abstract class AutomatedPartyOptionsVMBase : PartyOptionsVMBase
{
    protected AutomatedPartyOptionsVMBase(PartyAiEntitySettings settings, Action callback) : base(settings, callback)
    {
        AutoEquipToggle = new(new("{=PAI_AUTO_EQUIP}Auto-equip heroes (Full Auto)"), !settings.PreserveHeroEquipment,
            new("{=PAI_AUTO_EQUIP_HINT}In Full Auto, use unlocked inventory to improve battle gear after settlement visits and loot. Turn off to keep manual loadouts without changing recruitment or upgrades."));
        AutoEquipToggle.IsDisabled = settings.SettlementAutomation != SettlementAutomationLevel.Full;
        AutomationLevelDropdown = new(settings.SettlementAutomation,
            level => AutoEquipToggle.IsDisabled = level != SettlementAutomationLevel.Full);
    }

    [DataSourceProperty] public PartyAIOptionToggleVM AutoEquipToggle { get; }
    [DataSourceProperty] public PartyAIAutomationLevelDropdownVM AutomationLevelDropdown { get; }
    [DataSourceProperty] public string AutomationLevelText => new TextObject("{=PAI_AUTOMATION_LEVEL}Settlement Automation").ToString();
    [DataSourceProperty] public HintViewModel AutomationLevelHint => new(new TextObject("{=PAI_AUTOMATION_LEVEL_HINT}Choose what happens automatically after this party enters a town or village. Full Auto balances the template and optionally equips party heroes."));

    protected void ApplyAutomation()
    {
        Settings.PreserveHeroEquipment = !AutoEquipToggle.IsSelected;
        Settings.SettlementAutomation = AutomationLevelDropdown.SortOptions.SelectedItem?.Level ?? Settings.SettlementAutomation;
    }
}
