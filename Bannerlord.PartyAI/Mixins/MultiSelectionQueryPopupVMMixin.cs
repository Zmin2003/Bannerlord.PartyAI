using Bannerlord.PartyAI.ViewModels.Dialogs;
using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.ViewModels;
using System.Linq;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.MountAndBlade.ViewModelCollection.Inquiries;

namespace Bannerlord.PartyAI.Mixins;

[ViewModelMixin(nameof(MultiSelectionQueryPopUpVM.SetData))]
internal class MultiSelectionQueryPopupVMMixin : BaseViewModelMixin<MultiSelectionQueryPopUpVM>
{
    private readonly MultiSelectionQueryPopUpVM _vm;

    public MultiSelectionQueryPopupVMMixin(MultiSelectionQueryPopUpVM vm) : base(vm)
    {
        _vm = vm;
        OnRefresh();
    }

    [DataSourceProperty] public string SelectAllText => new TextObject("{=PAIxKOXkgPU}Select All").ToString();
    [DataSourceProperty] public bool IsSelectAllVisible { get; private set; }

    [DataSourceMethod]
    public void SelectAll()
    {
        if (!IsSelectAllVisible || _vm.InquiryElements is null) return;
        foreach (var e in _vm.InquiryElements)
        {
            if (e?.InquiryElement?.Identifier is SelectionItem && e.IsEnabled)
            {
                e.IsSelected = true;
                e.RefreshValues();
            }
        }
    }

    public override void OnRefresh()
    {
        base.OnRefresh();
        var elements = _vm.InquiryElements;
        bool ours = elements?.FirstOrDefault()?.InquiryElement?.Identifier is SelectionItem;
        IsSelectAllVisible = ours && elements is { Count: > 1 } && elements.Count <= _vm.MaxSelectableOptionCount;
        OnPropertyChangedWithValue(IsSelectAllVisible, nameof(IsSelectAllVisible));
        if (!ours || elements is null) return;

        _vm.SearchText = string.Empty;
        foreach (var e in elements)
        {
            if (e?.InquiryElement?.Identifier is SelectionItem { Selected: true } && e.IsEnabled)
            {
                e.IsSelected = true;
                e.RefreshValues();
            }
        }
    }
}
