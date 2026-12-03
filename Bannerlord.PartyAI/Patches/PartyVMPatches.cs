using HarmonyLib;
using HarmonyLib.PatchBuilder;
using TaleWorlds.CampaignSystem.ViewModelCollection.Party;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.Patches;

internal class PartyVMPatches
{
    public static void Apply(Harmony harmony)
    {
        harmony.Patch<PartyVM>()
            .Method(x => x.TitleLbl)
                .Postfix(TitleLblPostfix)
            .Method(x => x.ExecuteDone())
                .Postfix(ExecuteDonePostfix);
    }

    private static void TitleLblPostfix(ref string __result, PartyVM __instance)
    {
        if (__instance is null)
        {
            return;
        }

        if (__result != __instance.HeaderLbl)
        {
            __result = __instance.HeaderLbl;
        }
    }

    private static void ExecuteDonePostfix(PartyVM __instance)
    {
        try
        {
            if (__instance?.PartyScreenLogic is null)
            {
                return;
            }

            // refreshes text on done button tooltip if it didn't auto update itself
            if (!__instance.PartyScreenLogic.IsDoneActive())
            {
                __instance.IsDoneDisabled = true;
                if (__instance.DoneHint is not null)
                {
                    __instance.DoneHint.HintText = new TextObject("{=!}" + __instance.PartyScreenLogic.DoneReasonString);
                    __instance.OnPropertyChanged("DoneHint");
                }
                __instance.OnPropertyChanged("IsDoneDisabled");
            }
        }
        catch
        {
        }
    }
}
