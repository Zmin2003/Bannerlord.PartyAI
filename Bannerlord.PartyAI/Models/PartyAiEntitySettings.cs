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
    // Transient backoff for an inaccessible target or a failed recruitment search.
    // A new fallback or a new session always permits a fresh attempt.
    private CampaignTime? _fallbackFailure;
    internal bool FallbackRetryPending => _fallbackFailure?.ElapsedHoursUntilNow < 6f;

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
    // Missing in older saves. False preserves the previous Full Auto behaviour.
    [SaveableProperty(30)] public bool PreserveHeroEquipment { get; set; }
    internal bool ShouldEquipHeroes => SettlementAutomation == SettlementAutomationLevel.Full && !PreserveHeroEquipment;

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
        Composition = new PartyComposition(cloneFrom.Composition);
        CopyOptionsFrom(cloneFrom);
        if (cloneFrom.FallbackOrder is { Behavior: not PartyAiOrderType.None } fallback)
        {
            FallbackOrder = new PartyAiOrder(fallback);
        }
        ResetBudgets();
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

    // A potential leader may be a passenger in the player's party. Editing their
    // settings must not detach that party from its army or reset its AI.
    private MobileParty? LedParty => Hero?.PartyBelongedTo is { } party && party.LeaderHero == Hero
        ? party : null;

    internal void SetOrder(PartyAiOrderType behavior, IMapPoint? target = null)
    {
        if (Settlement != null || behavior == PartyAiOrderType.None)
        {
            return;
        }

        var party = LedParty;
        if (party?.Army is { } army && army.LeaderParty != party
            && army.LeaderParty?.LeaderHero != Hero.MainHero)
        {
            party.Army = null;
        }

        NormalizeOrderQueue();
        if (HasActiveOrder && !Order.IsFallback)
        {
            OrderQueue.Insert(0, Order);
        }
        Order = new PartyAiOrder(behavior, target);
        RequestRethink();
    }

    internal void Enqueue(PartyAiOrder order)
    {
        if (order.Behavior == PartyAiOrderType.None || Settlement != null)
        {
            return;
        }

        if (HasActiveOrder && !Order.IsFallback)
        {
            OrderQueue.Add(new PartyAiOrder(order));
        }
        else
        {
            SetOrder(order.Behavior, order.Target);
        }
    }

    internal void SetFallbackOrder(PartyAiOrder? order)
    {
        if (Settlement != null)
        {
            return;
        }

        _fallbackFailure = null;
        FallbackOrder = order is { Behavior: not PartyAiOrderType.None } ? new PartyAiOrder(order) : null;
        if (Order?.IsFallback == true)
        {
            ClearOrder();
        }
        TryStartFallback();
    }

    internal void TryStartFallback()
    {
        if (HasActiveOrder || FallbackOrder is not { } fallback || FallbackRetryPending
            || LedParty is not { Army: null, MapEvent: null } party
            || party == MobileParty.MainParty || party.Party is null
            || party.GetNumDaysForFoodToLast() <= 3)
        {
            return;
        }

        // Do not re-issue a completed visit, impossible escort or full-party
        // recruitment every hour. Keep the preference for when it becomes useful.
        switch (fallback.Behavior)
        {
            case PartyAiOrderType.RecruitFromTemplate:
                if (!AllowRecruitment || party.PartySizeRatio >= 1f) return;
                break;
            case PartyAiOrderType.PatrolClanLands:
                if (party.ActualClan?.Settlements is not { Count: > 0 }) return;
                break;
            case PartyAiOrderType.EscortParty:
                if (fallback.Target is not MobileParty escort || !CanEscort(party, escort)) return;
                break;
            case PartyAiOrderType.PatrolAroundPoint:
            case PartyAiOrderType.VisitSettlement:
            case PartyAiOrderType.StayInSettlement:
            case PartyAiOrderType.DefendSettlement:
                if (fallback.Target is not Settlement settlement
                    || (fallback.Behavior == PartyAiOrderType.VisitSettlement && party.CurrentSettlement == settlement)
                    || ((fallback.Behavior is PartyAiOrderType.VisitSettlement or PartyAiOrderType.StayInSettlement) && settlement.IsUnderSiege)
                    || (party.MapFaction != null && settlement.MapFaction != null
                        && FactionManager.IsAtWarAgainstFaction(party.MapFaction, settlement.MapFaction))) return;
                break;
            default:
                return;
        }

        Order = new PartyAiOrder(fallback.Behavior, fallback.Target, isFallback: true);
        RequestRethink();
    }

    internal static bool CanEscort(MobileParty? party, MobileParty target)
        => target != party && target.IsActive && !target.IsGarrison && !target.IsMilitia
            && (party?.MapFaction == null || target.MapFaction == null
                || !FactionManager.IsAtWarAgainstFaction(party.MapFaction, target.MapFaction));

    private void RequestRethink()
    {
        if (LedParty is { Ai: { } ai } party && party != MobileParty.MainParty && party.MapEvent == null)
        {
            ai.SetDoNotMakeNewDecisions(false);
            ai.RethinkAtNextHourlyTick = true;
        }
    }

    internal void ScrubLegacyOrders()
    {
        NormalizeOrderQueue();

        OrderQueue.RemoveAll(order => IsLegacyOrInvalidOrder(order) || order.IsFallback);
        if (FallbackOrder is not null && IsLegacyOrInvalidOrder(FallbackOrder))
        {
            FallbackOrder = null;
        }

        if ((Order != null && (IsLegacyOrInvalidOrder(Order)
                || (Order.IsFallback && (FallbackOrder == null || OrderQueue.Count > 0))))
            || (Order == null && OrderQueue.Count > 0))
        {
            ClearOrder();
        }
    }

    private static bool IsLegacyOrInvalidOrder(PartyAiOrder order)
        => order.Behavior is PartyAiOrderType.AttackParty or PartyAiOrderType.None
            || !Enum.IsDefined(typeof(PartyAiOrderType), order.Behavior)
            || order.AutomationToken > 0;

    private void NormalizeOrderQueue()
    {
        OrderQueue ??= new();
        OrderQueue.RemoveAll(order => order is null);
    }

    [MemberNotNullWhen(true, nameof(Order))]
    internal bool HasActiveOrder => Order != null && Order.Behavior != PartyAiOrderType.None;

    internal void ClearOrder(bool targetUnavailable = false)
    {
        if (Settlement != null)
        {
            return;
        }

        if (targetUnavailable && Order?.IsFallback == true)
        {
            _fallbackFailure = CampaignTime.Now;
        }
        NormalizeOrderQueue();
        RequestRethink();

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
        SetHorseBudget(settings.BuyHorsesBudget);
        MaxTroopTier = settings.MaxTroopTier;
        AllowRecruitment = settings.AllowRecruitment;
        FilterSettlements = settings.FilterSettlements;
        FilteredSettlements = settings.FilteredSettlements?.ToList() ?? new();
        AutoRecruitment = settings.AutoRecruitment;
        AutoRecruitmentPercentage = settings.AutoRecruitmentPercentage;
        DismissUnwantedTroops = settings.DismissUnwantedTroops;
        DismissUnwantedTroopsPercentage = settings.DismissUnwantedTroopsPercentage;
        PatrolRadius = settings.PatrolRadius;
        RecruitFromEnemySettlements = settings.RecruitFromEnemySettlements;
        SettlementAutomation = settings.SettlementAutomation;
        PreserveHeroEquipment = settings.PreserveHeroEquipment;
    }

    internal void SetHorseBudget(int amount)
    {
        int spent = Math.Max(0, BuyHorsesBudget - BuyHorsesBudgetToday);
        BuyHorsesBudget = Math.Max(0, amount);
        // Keep any overspend until tomorrow, even if the user later raises the cap.
        BuyHorsesBudgetToday = BuyHorsesBudget - spent;
    }

    internal void ResetBudgets()
    {
        BuyHorsesBudgetToday = BuyHorsesBudget;
        int convertedPerDay = SubModule.PartySettingsManager?.TroopsConvertedPerDay ?? 4;
        TroopsConvertibleToday = convertedPerDay > 0 ? convertedPerDay : int.MaxValue;
    }

    internal void DeductHorseBudget(int amount) => BuyHorsesBudgetToday -= amount;
    internal void DeductTroopsConvertibleToday(int amount) => TroopsConvertibleToday -= amount;

    internal void SetPartyTemplate(PAICustomTemplate? template, bool useRecommendedComposition = true)
    {
        PartyTemplate = template;
        if (useRecommendedComposition && template?.RecommendedComposition is not null)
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
        RequestRethink();
    }
}
