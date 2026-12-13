using Bannerlord.UIExtenderEx.Attributes;
using Bannerlord.UIExtenderEx.Prefabs2;

namespace Bannerlord.PartyAI.PrefabExtensions;

internal class MultiSelectionQueryPopupPrefabExtension
{
    [PrefabExtension("MultiSelectionQueryPopup", "descendant::ListPanel[@Id='MultiSelectionContentList']/Children")]
    internal class Popups : PrefabExtensionInsertPatch
    {
        public override InsertType Type => InsertType.Child;
        public override int Index => 2;

        [PrefabExtensionFileName]
        public string PatchFileName => "MultiSelectionQueryPopupInject";
    }
}
