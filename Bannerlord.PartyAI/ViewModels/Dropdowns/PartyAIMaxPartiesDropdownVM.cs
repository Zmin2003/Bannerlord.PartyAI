using Bannerlord.PartyAI.CampaignBehaviors;
using System;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core.ViewModelCollection.Selector;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels.Dropdowns;

public class PartyAIMaxPartiesDropdownVM : ViewModel
{
    public class PartyAIMaxPartiesSelectorItemVM : SelectorItemVM
    {
        public int Max { get; private set; }

        public PartyAIMaxPartiesSelectorItemVM(TextObject s, int max)
          : base(s)
        {
            Max = max;
        }
    }

    private SelectorVM<PartyAIMaxPartiesSelectorItemVM> _sortOptions = null!;

    [DataSourceProperty]
    public SelectorVM<PartyAIMaxPartiesSelectorItemVM> SortOptions
    {
        get
        {
            return _sortOptions;
        }
        set
        {
            if (value != _sortOptions)
            {
                _sortOptions = value;
                OnPropertyChangedWithValue(value, "SortOptions");
            }
        }
    }
    public PartyAIMaxPartiesDropdownVM()
    {
        SortOptions = new SelectorVM<PartyAIMaxPartiesSelectorItemVM>(-1, static _ => { });

        SortOptions.AddItem(new PartyAIMaxPartiesSelectorItemVM(new TextObject("{=PAIIqVpFFAi}Max"), 0));

        int warPartyLimit = Clan.PlayerClan?.WarPartyLimit ?? 0;
        int maxAutoParties = Campaign.Current?.GetCampaignBehavior<PartyAutoCreationBehavior>()?.AutoCreateClanPartiesMax ?? 0;

        for (int i = 1; i <= warPartyLimit || i <= maxAutoParties; i++)
        {
            SortOptions.AddItem(new PartyAIMaxPartiesSelectorItemVM(new TextObject("{=!}" + i.ToString()), i));
        }
        // Clamp like the sibling dropdowns: a negative saved value left
        // SelectedItem null and crashed the save point reading .Max.
        SortOptions.SelectedIndex = Math.Max(0, Math.Min(SortOptions.ItemList.Count - 1, maxAutoParties));
    }

}
