using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels.Dialogs;

// An inquiry's selection belongs to that popup, not to a global "next popup" flag.
internal sealed class SelectionItem(object value, bool selected = false)
{
    internal object Value { get; } = value;
    internal bool Selected { get; } = selected;
}

internal sealed class CopyPaste
{
    private enum Part { Composition, Template, Options, Orders, Fallback }

    private readonly PartyAiEntitySettings _snapshot;
    private readonly List<PartyAiOrder> _orders = new();
    private readonly HashSet<Part> _parts;
    private readonly bool _fromPlayer;

    private CopyPaste(PartyAiEntitySettings source, HashSet<Part> parts)
    {
        _parts = parts;
        _snapshot = new PartyAiEntitySettings(source);
        _fromPlayer = source.Hero == Hero.MainHero;
        if (source.HasActiveOrder && !source.Order.IsFallback)
        {
            _orders.Add(new PartyAiOrder(source.Order));
            _orders.AddRange(source.OrderQueue.Select(order => new PartyAiOrder(order)));
        }
    }

    internal static void Choose(PartyAiEntitySettings source, bool canOrder, Action<CopyPaste> callback)
    {
        var choices = new List<InquiryElement>();
        void Add(Part part, string label, string hint)
            => choices.Add(new InquiryElement(new SelectionItem(part), new TextObject(label).ToString(), null,
                true, new TextObject(hint).ToString()));

        Add(Part.Composition, "{=PAI42PrfM04}Party Composition", "{=PAI_COPY_RATIO}Match troop ratios to the destination template.");
        Add(Part.Template, "{=PAIrkbpwijb}Template", "{=PAI_COPY_TEMPLATE}Replace the template, keeping compatible ratios. No Template removes the destination template.");
        Add(Part.Options, "{=PAIQnwbXcqc}Options", "{=PAI_COPY_OPTIONS}Copy shared options only. Orders, templates and ratios are separate.");
        if (canOrder)
        {
            Add(Part.Orders, "{=PAI_ORDER_QUEUE}Order Queue", "{=PAI_COPY_QUEUE}Replace current and queued orders. An empty queue clears the destination queue.");
            Add(Part.Fallback, "{=PAI_COPY_FALLBACK}Fallback Order", "{=PAI_COPY_IDLE}Replace the fallback order. None clears it.");
        }

        MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
            new TextObject("{=PAIEv0gLuYi}Select which settings you would like to copy.").ToString(),
            new TextObject("{=PAIZZEi6e9F}Select one or more settings. Orders can only be pasted to eligible AI-led parties.").ToString(),
            choices, true, 1, choices.Count, GameTexts.FindText("str_ok").ToString(),
            GameTexts.FindText("str_cancel").ToString(), selected =>
            {
                if (selected is null) return;
                var parts = new HashSet<Part>(selected.Select(e => (e?.Identifier as SelectionItem)?.Value).OfType<Part>());
                if (parts.Count > 0) callback(new CopyPaste(source, parts));
            }, null));
    }

    internal bool CanPasteTo(PartyAiEntitySettings target, bool canOrder)
    {
        if (!_parts.Contains(Part.Orders) && !_parts.Contains(Part.Fallback)) return true;
        if (!canOrder) return false;

        bool CanUse(PartyAiOrder order) => order.Behavior switch
        {
            PartyAiOrderType.EscortParty => order.Target is TaleWorlds.CampaignSystem.Party.MobileParty escort
                && escort.LeaderHero != target.Hero && escort.IsActive,
            PartyAiOrderType.BesiegeSettlement => (_parts.Contains(Part.Options) ? _snapshot : target).AllowSieging,
            PartyAiOrderType.RecruitFromTemplate => (_parts.Contains(Part.Options) ? _snapshot : target).AllowRecruitment,
            _ => true
        };

        return (!_parts.Contains(Part.Orders) || _orders.All(CanUse))
            && (!_parts.Contains(Part.Fallback) || _snapshot.FallbackOrder == null || CanUse(_snapshot.FallbackOrder));
    }

    internal void Apply(PartyAiEntitySettings target, bool canOrder)
    {
        if (!CanPasteTo(target, canOrder)) return;

        if (_parts.Contains(Part.Options))
        {
            if (target.Settlement != null)
            {
                target.MaxTroopTier = _snapshot.MaxTroopTier;
            }
            else if (_fromPlayer || target.Hero == Hero.MainHero)
            {
                target.MaxTroopTier = _snapshot.MaxTroopTier;
                target.SettlementAutomation = _snapshot.SettlementAutomation;
                target.PreserveHeroEquipment = _snapshot.PreserveHeroEquipment;
                target.AllowRecruitment = _snapshot.AllowRecruitment;
                target.RecruitFromEnemySettlements = _snapshot.RecruitFromEnemySettlements;
            }
            else
            {
                target.CopyOptionsFrom(_snapshot);
            }
        }

        if (_parts.Contains(Part.Template))
        {
            target.SetPartyTemplate(_snapshot.PartyTemplate, useRecommendedComposition: false);
        }
        if (_parts.Contains(Part.Composition))
        {
            target.Composition = new PartyComposition(_snapshot.Composition);
            target.Composition.ApplyTemplate(target.PartyTemplate, out _);
        }

        if (_parts.Contains(Part.Orders))
        {
            target.ClearAllOrders();
            foreach (var order in _orders) target.Enqueue(order);
        }
        if (_parts.Contains(Part.Fallback))
        {
            target.SetFallbackOrder(_snapshot.FallbackOrder);
        }
    }
}
