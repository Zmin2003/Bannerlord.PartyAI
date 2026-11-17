using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace Bannerlord.PartyAI.Domain;

public static class Navigation
{
    public static MobileParty.NavigationType SanitizeNavigationType(MobileParty.NavigationType navigationType)
    {
        if (navigationType == MobileParty.NavigationType.None)
        {
            return MobileParty.NavigationType.Default;
        }

        // If the runtime value is outside the defined enum, treat it as Default.
        // This does not guarantee campaign caches support the value, so callers should still use safe wrappers.
        if (!Enum.IsDefined(typeof(MobileParty.NavigationType), navigationType))
        {
            return MobileParty.NavigationType.Default;
        }

        return navigationType;
    }

    public static Settlement? FindNearestSettlement(
        Func<Settlement, bool> condition,
        MobileParty mobileParty)
    {
        if (mobileParty is null)
        {
            return null;
        }

        return FindNearestSettlement(mobileParty, condition, mobileParty.NavigationCapability);
    }


    public static Settlement? FindNearestSettlement(
        IMapPoint mapPoint)
    {
        return FindNearestSettlement(mapPoint, null);
    }

    private static Settlement? FindNearestSettlement(
        IMapPoint mapPoint,
        Func<Settlement, bool>? condition,
        MobileParty.NavigationType navCapability = MobileParty.NavigationType.Default)
    {
        var sanitizedNavType = SanitizeNavigationType(navCapability);

        var query = Settlement.All.AsEnumerable();

        if (condition is not null)
        {
            query = query.Where(condition);
        }

        List<Settlement> candidates = query
            .OrderBy(settlement =>
                DistanceHelper.FindClosestDistanceFromMapPointToSettlement(
                    mapPoint,
                    settlement,
                    sanitizedNavType,
                    out _))
            .ToList();

        // Vary the pick slightly, but never skip past the last candidate:
        // with fewer candidates than the random skip, Skip() used to return
        // null even though valid targets existed, and callers treated that
        // as "no valid targets" and cleared the order.
        int skip = candidates.Count > 1
            ? MBRandom.RandomInt(Math.Min(5, candidates.Count))
            : 0;
        return candidates.Skip(skip).FirstOrDefault();
    }
}
