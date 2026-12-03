using System.Collections.Generic;
using Bannerlord.PartyAI.Domain.Models;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.SaveSystem;

namespace Bannerlord.PartyAI;

public class PAICustomTemplate
{
    private List<CharacterObject> _troops = new();

    [SaveableProperty(1)] public string Name { get; private set; }
    [SaveableProperty(2)] public TroopRoster UpgradeTargets { get; private set; }
    [SaveableProperty(3)]
    public List<CharacterObject> Troops
    {
        get => _troops;
        internal set
        {
            _troops = value ?? new();
            _troopCultures?.Clear();
        }
    }
    [SaveableProperty(4)] public PartyComposition? RecommendedComposition { get; private set; }
    [SaveableProperty(5)] public string? SourceId { get; private set; }
    public bool IsBuiltIn => SourceId?.StartsWith("builtin:") == true;
    private HashSet<CultureObject> _troopCultures = new();
    public HashSet<CultureObject> TroopCultures
    {
        get
        {
            _troopCultures ??= new();
            if (_troopCultures.Count == 0)
            {
                foreach (CharacterObject troop in Troops ?? [])
                {
                    if (troop?.Culture is null)
                    {
                        continue;
                    }

                    _troopCultures.Add(troop.Culture);
                }
            }
            return _troopCultures;
        }
    }

    public PAICustomTemplate(
        string name,
        TroopRoster upgradeTargets,
        PartyComposition? recommendedComposition = null,
        string? sourceId = null)
    {
        Name = name;
        UpgradeTargets = upgradeTargets;
        RecommendedComposition = recommendedComposition is null
            ? null
            : new PartyComposition(recommendedComposition);
        SourceId = sourceId;

        Troops = ResolveTroops().ToList();

        RecommendedComposition?.ApplyTemplate(this, out _);
    }

    internal void UpdateBuiltIn(
        string name,
        TroopRoster upgradeTargets,
        PartyComposition recommendedComposition,
        string sourceId)
    {
        Name = name;
        UpgradeTargets = upgradeTargets;
        RecommendedComposition = new PartyComposition(recommendedComposition);
        SourceId = sourceId;
        Troops = ResolveTroops().ToList();
        RecommendedComposition.ApplyTemplate(this, out _);
    }

    internal IEnumerable<CharacterObject> ResolveTroops()
    {
        List<CharacterObject> result = new();
        if (UpgradeTargets is null)
        {
            return result;
        }

        foreach (TroopRosterElement e in UpgradeTargets.GetTroopRoster())
        {
            foreach (CharacterObject troop in CharacterObject.All)
            {
                if (!troop.IsHero && (!troop.Culture?.IsBandit ?? false) && UpgradesTo(troop, e.Character))
                {
                    result.Add(troop);
                }
            }
        }

        return result.Distinct();
    }

    internal static bool UpgradesTo(CharacterObject troop, CharacterObject target)
    {
        if (troop is null || target is null)
        {
            return false;
        }

        if (troop == target)
        {
            return true;
        }

        if (troop.UpgradeTargets is null || troop.UpgradeTargets.Length == 0)
        {
            return false;
        }

        foreach (CharacterObject t in troop.UpgradeTargets)
        {
            if (t is null || t.Tier <= troop.Tier)
            {
                continue;
            }

            if (UpgradesTo(t, target))
            {
                return true;
            }
        }

        return false;
    }

    public bool Equals(PAICustomTemplate obj)
    {
        return Name?.Equals(obj?.Name) ?? false;
    }
}
