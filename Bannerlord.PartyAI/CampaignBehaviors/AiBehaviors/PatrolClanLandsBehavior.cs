using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Bannerlord.PartyAI.CampaignBehaviors.AiBehaviors;

internal class PatrolClanLandsBehavior : PartyOrderBehaviorBase
{
    private const int MaxPatrolDays = 4;
    private const int Outdated = 8;

    protected override PartyAiOrderType OrderType => PartyAiOrderType.PatrolClanLands;

    private readonly Dictionary<(string PartyId, string SettlementId), int> _daysTargetingDictionary = [];

    public override void RegisterEvents()
    {
        CampaignEvents.AiHourlyTickEvent.AddNonSerializedListener(this, OnAiHourlyTick);
        CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
        CampaignEvents.DailyTickPartyEvent.AddNonSerializedListener(this, OnDailyTickParty);
    }

    private void OnDailyTick()
    {
        TickAllTargets();
        ClearOutdatedTargets();
    }

    private void OnDailyTickParty(MobileParty party)
    {
        if (!IsPartyOrderRelevant(party, out var settings, out var order))
        {
            return;
        }

        TryPickNewTarget(party, settings, order);
    }

    private void OnAiHourlyTick(MobileParty party, PartyThinkParams thinkParams)
    {
        if (!IsPartyOrderRelevant(party, out var settings, out var order))
        {
            return;
        }

        if (!ShouldContinueExecutingOrder(party, settings, order))
        {
            return;
        }

        if (order.Target is not Settlement targetSettlement)
        {
            order.Target = null;
            return;
        }

        if (!TryNavigateToSettlement(party, targetSettlement, AiBehavior.PatrolAroundPoint, thinkParams))
        {
            order.Target = null;
            return; // Fallback to default AI until settlement is rerolled
        }
    }

    private bool ShouldContinueExecutingOrder(MobileParty party, PartyAiEntitySettings settings, PartyAiOrder order)
    {
        var target = order.Target as Settlement;
        return (target is not null
                && party.MapFaction is not null
                && target.MapFaction is not null
                && !FactionManager.IsAtWarAgainstFaction(party.MapFaction, target.MapFaction))
            || TryPickNewTarget(party, settings, order);
    }

    private bool TryPickNewTarget(MobileParty party, PartyAiEntitySettings settings, PartyAiOrder order)
    {
        if (Campaign.Current is null)
        {
            return false;
        }

        var ownedSettlements = party.ActualClan?.Settlements;
        if (ownedSettlements is null || ownedSettlements.Count == 0)
        {
            settings.ClearOrder();
            return false;
        }

        var clanSettlements = ownedSettlements
            .Where(settlement => settlement is not null && !IsBlacklisted(settlement, party))
            .ToMBList();

        if (clanSettlements.Count == 0)
        {
            // All owned settlements are temporarily blacklisted (for example, a single-fief clan).
            // Fall back to all owned settlements instead of cancelling the player's patrol order.
            clanSettlements = ownedSettlements
                .Where(settlement => settlement is not null)
                .ToMBList();
        }

        if (clanSettlements.Count == 0)
        {
            settings.ClearOrder();
            return false;
        }

        var averageDistance = Campaign.Current.GetAverageDistanceBetweenClosestTwoTownsWithNavigationType(MobileParty.NavigationType.Default);
        var range = averageDistance * settings.PatrolRadius;
        var maxDistanceSq = range * 2f * (range * 2f);

        var settlementsByDistance = clanSettlements
            .Select(settlement => (Settlement: settlement, DistanceSquared: settlement.Position.DistanceSquared(party.Position)))
            .OrderBy(tuple => tuple.DistanceSquared)
            .ToArray();
        var closest = settlementsByDistance[0];

        Settlement target;
        // Away from clan lands
        if (closest.DistanceSquared > maxDistanceSq)
        {
            target = closest.Settlement;
        }
        else
        {
            // Variety in patrols
            var random = MBRandom.RandomFloat;
            if (random < 0.01f)
            {
                // 1% to switch to a completely random clan settlement
                target = clanSettlements.GetRandomElement();
            }
            else if (random < 0.25f)
            {
                // 25% to switch to a random clan settlement within range
                var settlementsInRange = settlementsByDistance
                    .Where(tuple => tuple.DistanceSquared <= maxDistanceSq)
                    .ToArray();

                target = settlementsInRange.Length > 0
                    ? settlementsInRange.GetRandomElement().Settlement
                    : closest.Settlement;
            }
            else
            {
                target = closest.Settlement;
            }
        }

        order.Target = target;
        AddTargetIfMissing(target, party);
        return true;
    }

    private bool IsBlacklisted(Settlement settlement, MobileParty mobileParty)
    {
        if (string.IsNullOrEmpty(mobileParty.StringId) || string.IsNullOrEmpty(settlement.StringId))
        {
            return false;
        }

        _daysTargetingDictionary.TryGetValue((mobileParty.StringId, settlement.StringId), out int days);
        return days > MaxPatrolDays;
    }

    private void ClearOutdatedTargets()
    {
        var toClear = _daysTargetingDictionary
            .Where(pair => pair.Value > Outdated)
            .Select(pair => pair.Key)
            .ToArray();

        foreach (var key in toClear)
        {
            _daysTargetingDictionary.Remove(key);
        }
    }

    private void TickAllTargets()
    {
        var keys = _daysTargetingDictionary.Keys.ToArray();
        foreach (var key in keys)
        {
            _daysTargetingDictionary[key]++;
        }
    }

    private void AddTargetIfMissing(Settlement settlement, MobileParty mobileParty)
    {
        if (string.IsNullOrEmpty(mobileParty.StringId) || string.IsNullOrEmpty(settlement.StringId))
        {
            return;
        }

        var key = (mobileParty.StringId, settlement.StringId);
        if (!_daysTargetingDictionary.ContainsKey(key))
        {
            _daysTargetingDictionary[key] = 0;
        }
    }
}
