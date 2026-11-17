using Bannerlord.PartyAI.Models;
using Bannerlord.PartyAI.ViewModels.Dropdowns;
using System;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels.MenuOptionVMs;

public class PartyAIGarrisonOptionsVM : PartyOptionsVMBase
{
    public PartyAIGarrisonOptionsVM(PartyAiEntitySettings settings, Action callback)
        : base(settings, callback)
    {
        if (Settings.Settlement != null)
        {
            TitleText = new TextObject("{=PAI5VM6usUh}Edit Garrison Options for {SETTLEMENT}")
                .SetTextVariable("SETTLEMENT", settings.Settlement?.Name ?? TextObject.GetEmpty())
                .ToString();
        }
        else
        {
            TitleText = new TextObject("{=PAIy61wxVLV}Edit Garrison Options").ToString();
        }

        MaxTroopTierDropdown = new(settings.MaxTroopTier);

        RefreshValues();
    }

    [DataSourceProperty] public string AcceptText => new TextObject("{=bV75iwKa}Save").ToString();
    [DataSourceProperty] public string CancelText => GameTexts.FindText("str_cancel").ToString();
    [DataSourceProperty] public string TitleText { get; private set; }
    [DataSourceProperty] public PartyAIMaxTroopTierDropdownVM MaxTroopTierDropdown { get; private set; }
    [DataSourceProperty] public string MaxTroopTierText => new TextObject("{=PAIn4UJJg3a}Max Troop Tier").ToString();
    [DataSourceProperty] public HintViewModel MaxTroopTierHint => new(new TextObject("{=PAIKeTFa2PX}Maximum troop tier to upgrade troops to. If you lower this setting while there are higher tier troops in the party, they will be downgraded."));

    protected override void ApplyToSettings()
    {
        Settings.MaxTroopTier = MaxTroopTierDropdown.SortOptions.SelectedItem?.Max ?? 0;
    }
}
