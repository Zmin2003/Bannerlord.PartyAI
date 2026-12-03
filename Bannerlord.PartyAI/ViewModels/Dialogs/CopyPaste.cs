using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Mixins;
using Bannerlord.PartyAI.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels.Dialogs;

internal static class CopyPaste
{
    private static PartyAiEntitySettings? _source;

    internal static void CopyCallback(PartyAiEntitySettings? source, Action<List<InquiryElement>>? callback)
    {
        if (source is null || callback is null)
        {
            return;
        }

        _source = source;

        string title = new TextObject("{=PAIEv0gLuYi}Select which settings you would like to copy.").ToString();
        string description = new TextObject("{=PAIZZEi6e9F}You may select more than one option.").ToString();

        List<InquiryElement> newList = new();
        string compositionText = new TextObject("{=PAI42PrfM04}Party Composition").ToString();
        string templateText = new TextObject("{=PAIrkbpwijb}Template").ToString();
        string orderText = new TextObject("{=PAI6XKZojTt}Order").ToString();
        string optionsText = new TextObject("{=PAIQnwbXcqc}Options").ToString();
        TextObject hint = new TextObject("{=!}{HERO}'s {OPTION}")
            .SetTextVariable(
                "HERO",
                _source.Hero?.Name ?? _source.Settlement?.Name ?? TextObject.GetEmpty());

        newList.Add(new InquiryElement(source.Composition, compositionText, null, true, hint.SetTextVariable("OPTION", compositionText).ToString()));
        newList.Add(new InquiryElement(source.PartyTemplate, templateText, null, true, hint.SetTextVariable("OPTION", templateText).ToString()));
        if (_source.Settlement == null)
        {
            if (!SubModule.PartySettingsManager.IsCaravanManageable(_source.Hero))
            {
                newList.Add(new InquiryElement(source.Order ?? new PartyAiOrder(PartyAiOrderType.None), orderText, null, true, hint.SetTextVariable("OPTION", orderText).ToString()));
            }
            newList.Add(new InquiryElement(source, optionsText, null, true, hint.SetTextVariable("OPTION", optionsText).ToString()));
        }

        MultiSelectionQueryPopupVMMixin.AddClanBanners = true;
        MBInformationManager.ShowMultiSelectionInquiry(
            new MultiSelectionInquiryData(
                title,
                description,
                newList,
                isExitShown: true,
                1,
                newList.Count,
                GameTexts.FindText("str_ok").ToString(),
                GameTexts.FindText("str_cancel").ToString(),
                callback,
                null));
    }

    internal static void CopySettings(PartyAiEntitySettings? settings, InquiryElement? source)
    {
        if (settings is null || source is null)
        {
            return;
        }

        if (source.Identifier is PartyComposition composition)
        {
            settings.Composition = new PartyComposition(composition);
        }

        if (source.Identifier is PAICustomTemplate template)
        {
            settings.SetPartyTemplate(template);
        }

        if (source.Identifier is PartyAiOrder order)
        {
            // Explicitly wipe the target's existing order state
            settings.ClearAllOrders();

            if (order.Behavior != PartyAiOrderType.None && _source is not null)
            {
                // Reconstruct the order state using clones to avoid reference sharing.
                if (_source.Order is not null)
                {
                    settings.SetOrder(_source.Order.Behavior, _source.Order.Target);
                }

                foreach (PartyAiOrder queuedOrder in _source.OrderQueue ?? Enumerable.Empty<PartyAiOrder>())
                {
                    if (queuedOrder is not null)
                    {
                        settings.OrderQueue.Add(new PartyAiOrder(queuedOrder));
                    }
                }
            }
        }

        if (source.Identifier is PartyAiEntitySettings sourceSettings)
        {
            settings.CopyOptionsFrom(sourceSettings);
        }

        if (source.Identifier is null)
        {
            settings.SetPartyTemplate(null);
        }
    }
}
