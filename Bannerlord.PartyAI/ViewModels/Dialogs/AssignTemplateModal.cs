using Bannerlord.PartyAI.Models;
using System;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels.Dialogs;

internal static class AssignTemplateModal
{
    public static void Show(PartyAiEntitySettings? toAssign, Action? onConfirm = null)
    {
        if (toAssign is null)
        {
            return;
        }

        var title = GetTitle(toAssign);
        var elements = Modal.CreateTemplateInquiryElements(includeNone: true);

        Modal.ShowMultiSelection(
            title: title,
            affirmativeText: GameTexts.FindText("str_ok"),
            negativeText: GameTexts.FindText("str_cancel"),
            inquiryElements: elements,
            isSearchAvailable: true,
            affirmativeAction: list =>
            {
                if (list is null || list.Count == 0)
                {
                    return;
                }

                var template = list.FirstOrDefault()?.Identifier as PAICustomTemplate;
                toAssign.SetPartyTemplate(template);
                onConfirm?.Invoke();
            });
    }

    private static TextObject GetTitle(PartyAiEntitySettings toAssign)
    {
        if (toAssign.Hero != null)
        {
            return new TextObject("{=PAI6hwc2LSt}Select a new template for {LEADER}'s Party")
                .SetTextVariable("LEADER", toAssign.Hero.Name ?? TextObject.GetEmpty());
        }

        if (toAssign.Settlement != null)
        {
            return new TextObject("{=PAI1HObVpcg}Select a new template for {SETTLEMENT}'s Garrison")
                .SetTextVariable("SETTLEMENT", toAssign.Settlement.Name ?? TextObject.GetEmpty());
        }

        return new TextObject("{=PAI9HyjJ7ss}Select a new template");
    }
}
