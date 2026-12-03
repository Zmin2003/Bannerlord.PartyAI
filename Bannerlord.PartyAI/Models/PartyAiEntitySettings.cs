using Bannerlord.PartyAI.Domain.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.SaveSystem;

namespace Bannerlord.PartyAI.Models;

public class PartyAiEntitySettings
{
    // Retired SaveableProperty IDs (never reuse):
    //   2 - native Hero.CanJoinArmy
    //   3 - native Hero.CanDonateTroopsToGarrison
    //   4 - native Hero.CanRaid
    //   9 - pre-1.5 objective cache (handled by PartyAiSaveCompatibilityPatches)
    [SaveableProperty(1)] public Hero? Hero { get; private set; }
    [SaveableProperty(5)] public PAICustomTemplate? PartyTemplate { get; set; }
    [SaveableProperty(6)] public PartyComposition Composition { get; set; }
    [SaveableProperty(7)] public bool AllowLordPrisoners { get; set; } = true;
    [SaveableProperty(8)] public PartyAiOrder? Order { get; private set; }
    [SaveableProperty(10)] public bool AllowSieging { get; set; } = true;
    [SaveableProperty(11)] public Settlement? Settlement { get; private set; }
    [SaveableProperty(12)] public bool BuyHorses { get; set; }
    [SaveableProperty(13)] public int BuyHorsesBudget { get; set; } = 500;
    [SaveableProperty(14)] public int BuyHorsesBudgetToday { get; private set; } = 500;
    [SaveableProperty(15)] public int MaxTroopTier { get; set; }
    [SaveableProperty(16)] public int TroopsConvertibleToday { get; private set; } = 5;
    [SaveableProperty(17)] public PartyAiOrder? FallbackOrder { get; private set; }
    [SaveableProperty(18)] public bool AllowRecruitment { get; set; } = true;
    [SaveableProperty(19)] public bool FilterSettlements { get; set; } = false;
    [SaveableProperty(20)] public List<Settlement> FilteredSettlements { get; set; } = new();
    [SaveableProperty(21)] public List<PartyAiOrder> OrderQueue { get; set; } = new();
    [SaveableProperty(22)] public bool AutoRecruitment { get; set; } = true;
    [SaveableProperty(23)] public float AutoRecruitmentPercentage { get; set; } = 0.5f;
    [SaveableProperty(24)] public bool DismissUnwantedTroops { get; set; } = false;
    [SaveableProperty(25)] public float DismissUnwantedTroopsPercentage { get; set; } = 0.8f;
    [SaveableProperty(26)] public bool AllowTakeTroopsFromSettlement { get; set; } = false;
    [SaveableProperty(27)] public float PatrolRadius { get; set; } = 1f;
    [SaveableProperty(28)] public bool RecruitFromEnemySettlements { get; set; } = false;
    [SaveableProperty(29)] public SettlementAutomationLevel SettlementAutomation { get; set; } = SettlementAutomationLevel.Full;

    public PartyAiEntitySettings()
    {
        Composition = new PartyComposition(0.35f, 0.30f, 0.20f, 0.15f);
    }

    public PartyAiEntitySettings(Hero? hero) : this()
    {
        Hero = hero;
    }

    public PartyAiEntitySettings(Settlement settlement) : this()
    {
        Settlement = settlement;
    }

    public PartyAiEntitySettings(PartyAiEntitySettings cloneFrom)
    {
        PartyTemplate = cloneFrom.PartyTemplate;
        Composition = cloneFrom.Composition is not null
            ? new PartyComposition(cloneFrom.Composition)
            : new PartyComposition(0.35f, 0.30f, 0.20f, 0.15f);
        CopyOptionsFrom(cloneFrom);
    }

    public PartyAiEntitySettings(
        PartyAiEntitySettings cloneFrom,
        Hero? hero) : this(cloneFrom)
    {
        Hero = hero;
    }

    public PartyAiEntitySettings(
        PartyAiEntitySettings cloneFrom,
        Settlement settlement) : this(cloneFrom)
    {
        Settlement = settlement;
    }

    internal void SetOrder(PartyAiOrderType behavior, IMapPoint? target = null)
    {
        var order = new PartyAiOrder(behavior, target);

        if (Settlement != null)
        {
            return;
        }

        var party = Hero?.PartyBelongedTo;
        var army = party?.Army;
        var armyLeader = army?.LeaderParty?.LeaderHero;
        if (army is not null
            && armyLeader != Hero
            && armyLeader != Hero.MainHero)
        {
            party!.Army = null;
        }

        NormalizeOrderQueue();
        if (HasActiveOrder)
        {
            OrderQueue.Insert(0, Order);
        }

        Order = order;
    }

    internal void SetFallbackOrder(PartyAiOrderType behavior, IMapPoint? target = null)
    {
        var order = new PartyAiOrder(behavior, target);

        if (Settlement != null)
        {
            return;
        }

        FallbackOrder = order;
    }

    internal void ScrubLegacyOrders()
    {
        NormalizeOrderQueue();

        OrderQueue.RemoveAll(IsLegacyOrInvalidOrder);

        if (Order is not null && IsLegacyOrInvalidOrder(Order))
        {
            Order = null;
            if (OrderQueue.Count > 0)
            {
                Order = OrderQueue[0];
                OrderQueue.RemoveAt(0);
            }

            Hero?.PartyBelongedTo?.Ai?.SetDoNotMakeNewDecisions(false);
        }

        if (FallbackOrder is not null && IsLegacyOrInvalidOrder(FallbackOrder))
        {
            FallbackOrder = null;
        }
    }

    private static bool IsLegacyOrInvalidOrder(PartyAiOrder order)
        => order.Behavior == PartyAiOrderType.AttackParty
            || !Enum.IsDefined(typeof(PartyAiOrderType), order.Behavior)
            || order.AutomationToken > 0;

    private void NormalizeOrderQueue()
    {
        OrderQueue ??= new();
        OrderQueue.RemoveAll(order => order is null);
    }

    [MemberNotNullWhen(true, nameof(Order))]
    internal bool HasActiveOrder => Order != null && Order.Behavior != PartyAiOrderType.None;

    internal void ClearOrder()
    {
        if (Settlement != null)
        {
            return;
        }

        NormalizeOrderQueue();
        Hero?.PartyBelongedTo?.Ai?.SetDoNotMakeNewDecisions(false);

        Order = null;

        if (OrderQueue.Count > 0)
        {
            Order = OrderQueue[0];
            OrderQueue.RemoveAt(0);
        }
    }

    internal void ClearAllOrders()
    {
        NormalizeOrderQueue();
        OrderQueue.Clear();
        ClearOrder();
    }

    internal void CopyOptionsFrom(PartyAiEntitySettings settings)
    {
        if (settings is null)
        {
            return;
        }

        AllowTakeTroopsFromSettlement = settings.AllowTakeTroopsFromSettlement;
        AllowSieging = settings.AllowSieging;
        AllowLordPrisoners = settings.AllowLordPrisoners;
        BuyHorses = settings.BuyHorses;
        Composition = settings.Composition is not null
            ? new PartyComposition(settings.Composition)
            : new PartyComposition(0.35f, 0.30f, 0.20f, 0.15f);
        BuyHorsesBudget = settings.BuyHorsesBudget;
        MaxTroopTier = settings.MaxTroopTier;
        AllowRecruitment = settings.AllowRecruitment;
        FilterSettlements = settings.FilterSettlements;
        FilteredSettlements = settings.FilteredSettlements?.ToList() ?? new();
        OrderQueue = settings.OrderQueue?
            .Where(order => order is not null)
            .Select(order => new PartyAiOrder(order))
            .ToList() ?? [];
        AutoRecruitment = settings.AutoRecruitment;
        AutoRecruitmentPercentage = settings.AutoRecruitmentPercentage;
        DismissUnwantedTroops = settings.DismissUnwantedTroops;
        DismissUnwantedTroopsPercentage = settings.DismissUnwantedTroopsPercentage;
        PatrolRadius = settings.PatrolRadius;
        RecruitFromEnemySettlements = settings.RecruitFromEnemySettlements;
        SettlementAutomation = settings.SettlementAutomation;

        if (settings.FallbackOrder is not null)
        {
            SetFallbackOrder(
                settings.FallbackOrder.Behavior,
                settings.FallbackOrder.Target);
        }

        ResetBudgets();
    }

    internal void ResetBudgets()
    {
        BuyHorsesBudgetToday = BuyHorsesBudget;
        int convertedPerDay = SubModule.PartySettingsManager?.TroopsConvertedPerDay ?? 4;
        TroopsConvertibleToday = convertedPerDay > 0 ? convertedPerDay : int.MaxValue;
    }

    internal void DeductHorseBudget(int amount) => BuyHorsesBudgetToday -= amount;
    internal void DeductTroopsConvertibleToday(int amount) => TroopsConvertibleToday -= amount;

    internal void SetPartyTemplate(PAICustomTemplate? template)
    {
        PartyTemplate = template;
        if (template?.RecommendedComposition is not null)
        {
            Composition = new PartyComposition(template.RecommendedComposition);
        }
        Composition ??= new PartyComposition(0.35f, 0.30f, 0.20f, 0.15f);
        Composition.ApplyTemplate(template, out _);

        // Only affect recruiting targets
        if (HasActiveOrder && Order?.Behavior == PartyAiOrderType.RecruitFromTemplate && template != null)
        {
            if (Order!.Target is Settlement settlement)
            {
                var cultures = template.TroopCultures;
                if (cultures is { Count: > 0 } && !cultures.Contains(settlement.Culture))
                {
                    Order.Target = null;
                }
            }
            else
            {
                // If recruit order is active but target isn't a Settlement, clear it defensively.
                Order.Target = null;
            }
        }

        // Unlock party AI so it will re-evaluate on next hourly tick
        MobileParty? ownedParty = Hero?.PartyBelongedTo;
        if (ownedParty?.Ai != null)
        {
            ownedParty.Ai.SetDoNotMakeNewDecisions(false);
            ownedParty.Ai.RethinkAtNextHourlyTick = true;
        }
    }
}
