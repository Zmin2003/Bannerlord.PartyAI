using Bannerlord.PartyAI.Domain;
using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace Bannerlord.PartyAI.CampaignBehaviors;

internal class PartyAITroopRecruiter : CampaignBehaviorBase
{
    private bool _firingEvent = false;

    internal static bool IsTroopConversionAllowedForParty(MobileParty? party)
    {
        if (party is null || SubModule.PartySettingsManager is null)
        {
            return false;
        }

        if (party.IsGarrison)
        {
            return SubModule.PartySettingsManager.AllowTroopConversionForGarrisons
                && SubModule.PartySettingsManager.IsGarrisonManageable(party.CurrentSettlement);
        }

        if (party.LeaderHero is not Hero leader)
        {
            return false;
        }

        if (party.IsCaravan)
        {
            return SubModule.PartySettingsManager.AllowCaravanConversion(leader);
        }

        if (party == MobileParty.MainParty)
        {
            return SubModule.PartySettingsManager.AllowTroopConversion;
        }

        return SubModule.PartySettingsManager.AllowTroopConversion
            && SubModule.PartySettingsManager.IsHeroManageable(leader);
    }

    public override void SyncData(IDataStore dataStore)
    {
    }

    public override void RegisterEvents()
    {
        CampaignEvents.OnTroopRecruitedEvent.AddNonSerializedListener(this, OnTroopRecruited);
        CampaignEvents.OnLootDistributedToPartyEvent.AddNonSerializedListener(this, OnLootDistributedToParty);
        CampaignEvents.DailyTickPartyEvent.AddNonSerializedListener(this, DailyTickParty);
        CampaignEvents.DailyTickSettlementEvent.AddNonSerializedListener(this, DailyTickSettlement);
        CampaignEvents.HourlyTickPartyEvent.AddNonSerializedListener(this, OnHourlyTickParty);
    }

    private void OnHourlyTickParty(MobileParty party)
    {
        var hero = party?.LeaderHero;
        if (SubModule.PartySettingsManager is null
            || !SubModule.PartySettingsManager.IsHeroManageable(hero))
        {
            return;
        }

        var settings = SubModule.PartySettingsManager.Settings(hero);
        DismissUnwantedTroops(settings, party);
    }

    private void OnLootDistributedToParty(PartyBase winnerParty, PartyBase defeatedParty, ItemRoster lootedItems)
    {
        if (winnerParty?.MobileParty is not MobileParty mobileParty
            || winnerParty.LeaderHero is not Hero leader
            || !IsTroopConversionAllowedForParty(mobileParty))
        {
            return;
        }

        var heroSettings = SubModule.PartySettingsManager.Settings(leader);
        if (heroSettings?.PartyTemplate == null)
        {
            return;
        }

        ExchangeRoster(winnerParty.MemberRoster, heroSettings, leader, null);
    }

    private void DailyTickSettlement(Settlement settlement)
    {
        if (SubModule.PartySettingsManager is null
            || settlement?.Town?.GarrisonParty?.MemberRoster == null
            || settlement.Owner == null)
        {
            return;
        }

        if (settlement.IsUnderSiege || settlement.InRebelliousState)
        {
            return;
        }

        if (!SubModule.PartySettingsManager.AllowTroopConversionForGarrisons
            || !SubModule.PartySettingsManager.IsGarrisonManageable(settlement))
        {
            return;
        }

        PartyAiEntitySettings settings = SubModule.PartySettingsManager.Settings(settlement);
        if (settings.PartyTemplate == null)
        {
            return;
        }

        ExchangeRoster(settlement.Town.GarrisonParty.MemberRoster, settings, null, settlement);
    }

    private void DailyTickParty(MobileParty party)
    {
        if (party is null
            || party.LeaderHero is not Hero leader
            || !IsTroopConversionAllowedForParty(party))
        {
            return;
        }

        if (party.MapEvent != null)
        {
            return;
        }

        PartyAiEntitySettings heroSettings = SubModule.PartySettingsManager.Settings(leader);
        if (heroSettings.PartyTemplate == null)
        {
            return;
        }

        ExchangeRoster(party.MemberRoster, heroSettings, leader, null);
    }

    private void OnTroopRecruited(Hero recruiter, Settlement settlement, Hero recruitmentSource, CharacterObject troop, int count)
    {
        if (_firingEvent
            || recruiter?.PartyBelongedTo is not MobileParty party
            || troop is null
            || count <= 0
            || !IsTroopConversionAllowedForParty(party))
        {
            return;
        }

        PartyAiEntitySettings heroSettings = SubModule.PartySettingsManager.Settings(recruiter);
        if (heroSettings.PartyTemplate is null || heroSettings.TroopsConvertibleToday <= 0)
        {
            return;
        }

        if (heroSettings.PartyTemplate.Troops?.Contains(troop) == true
            && !Recruitment.IsOverMaxTier(troop, heroSettings.MaxTroopTier))
        {
            return;
        }

        ExchangeClanTroops(recruiter, party.MemberRoster, troop, count, true);
    }

    private void DismissUnwantedTroops(PartyAiEntitySettings settings, MobileParty? party)
    {
        if (party?.Party is null
            || party.MemberRoster is null
            || !settings.DismissUnwantedTroops
            || party.PartySizeRatio < settings.DismissUnwantedTroopsPercentage)
        {
            return;
        }

        int max = (int)((party.PartySizeRatio - settings.DismissUnwantedTroopsPercentage) * party.Party.PartySizeLimit);
        if (max <= 0)
        {
            return;
        }

        TroopRoster roster = party.MemberRoster;

        int gotRidOf = 0;
        while (gotRidOf < max)
        {
            List<TroopRosterElement> troops = roster.GetTroopRoster().ToList();
            troops.Shuffle();
            int thisRun = 0;
            foreach (TroopRosterElement e in troops)
            {
                if (e.Character is null || e.Character.IsHero) { continue; }
                if (gotRidOf >= max) { return; }
                if ((settings.PartyTemplate != null
                    && settings.PartyTemplate.Troops?.Contains(e.Character) != true)
                    || Recruitment.IsOverMaxTier(e.Character, settings.MaxTroopTier))
                {
                    roster.RemoveTroop(e.Character, 1);
                    gotRidOf++;
                    thisRun++;
                    roster.RemoveZeroCounts();
                }
            }
            if (thisRun == 0)
            {
                break;
            }
        }

        if (gotRidOf >= max)
        {
            return;
        }

        PartyComposition comp = Recruitment.GetPartyComposition(party.Party, settings);
        Dictionary<FormationClass, int> overages = new();
        foreach (FormationClass formation in new FormationClass[] { FormationClass.Infantry, FormationClass.Ranged, FormationClass.Cavalry, FormationClass.HorseArcher })
        {
            float overage = comp[formation] - settings.Composition[formation];
            int count = (int)(overage * party.Party.PartySizeLimit);
            if (settings.Composition[formation] == 0f && count == 0 && overage * party.Party.PartySizeLimit > 0.9f)
            {
                count = 1;
            }
            overages[formation] = count;
        }

        foreach (KeyValuePair<FormationClass, int> overage in overages.Where(o => o.Value > 0))
        {
            if (gotRidOf >= max)
            {
                return;
            }

            int remainingOverage = overage.Value;
            List<TroopRosterElement> troops = roster.GetTroopRoster().ToList();
            troops.Shuffle();

            foreach (TroopRosterElement e in troops)
            {
                if (gotRidOf >= max || remainingOverage <= 0)
                {
                    break;
                }

                if (e.Character is null || e.Character.IsHero)
                {
                    continue;
                }

                var upgradeTargets = Recruitment.UpgradeTargets(
                    e.Character,
                    maxTierOnly: true,
                    template: settings.PartyTemplate)
                    .ConvertAll(t => t.DefaultFormationClass.FallbackClass());

                if (!upgradeTargets.Contains(overage.Key))
                {
                    continue;
                }

                // if another formation needs this troop to upgrade to it, don't dismiss it
                if (upgradeTargets.Any(t => overages[t] < 0))
                {
                    continue;
                }

                while (gotRidOf < max && remainingOverage > 0 && roster.GetTroopCount(e.Character) > 0)
                {
                    roster.RemoveTroop(e.Character, 1);
                    gotRidOf++;
                    remainingOverage--;
                    roster.RemoveZeroCounts();
                }
            }
        }
    }

    private void ExchangeRoster(
        TroopRoster roster,
        PartyAiEntitySettings settings,
        Hero? hero,
        Settlement? settlement)
    {
        PAICustomTemplate? template = settings.PartyTemplate;
        if (template is null || roster is null)
        {
            return;
        }

        List<TroopRosterElement> troops = roster.GetTroopRoster().ToList();
        troops.Shuffle();
        foreach (TroopRosterElement e in troops)
        {
            if (e.Character is null)
            {
                continue;
            }

            if (template.Troops?.Contains(e.Character) != true
                || Recruitment.IsOverMaxTier(e.Character, settings.MaxTroopTier))
            {
                if (settings.TroopsConvertibleToday <= 0)
                {
                    break;
                }

                ExchangeClanTroops(hero, roster, e.Character, e.Number - e.WoundedNumber, false, settlement);
            }
        }
    }

    internal int BalancePartyNow(MobileParty party, PartyAiEntitySettings settings)
    {
        if (party?.MemberRoster is null
            || party.Party is null
            || party.LeaderHero is null
            || settings?.PartyTemplate is null
            || !IsTroopConversionAllowedForParty(party))
        {
            return 0;
        }

        int budgetBefore = settings.TroopsConvertibleToday;
        ExchangeRoster(party.MemberRoster, settings, party.LeaderHero, null);
        BalanceComposition(party, settings);
        return Math.Max(0, budgetBefore - settings.TroopsConvertibleToday);
    }

    private void BalanceComposition(MobileParty party, PartyAiEntitySettings settings)
    {
        int maximumIterations = Math.Max(16, party.MemberRoster.TotalManCount * 2);
        for (int iteration = 0;
            iteration < maximumIterations && settings.TroopsConvertibleToday > 0;
            iteration++)
        {
            PartyComposition composition = Recruitment.GetPartyComposition(party.Party, settings);
            var missing = composition.MissingTroops(settings.Composition, party.Party.PartySizeLimit);
            if (!missing.Values.Any(n => n < 0))
            {
                return;
            }

            bool converted = false;
            foreach (TroopRosterElement element in party.MemberRoster.GetTroopRoster().ToList())
            {
                if (element.Character is null || element.Character.IsHero || element.Number <= element.WoundedNumber)
                {
                    continue;
                }

                List<FormationClass> targetClasses = Recruitment
                    .UpgradeTargets(element.Character, true, settings.PartyTemplate)
                    .Select(target => target.DefaultFormationClass.FallbackClass())
                    .Distinct()
                    .ToList();
                if (targetClasses.Count != 1 || !missing.TryGetValue(targetClasses[0], out int delta) || delta >= 0)
                {
                    continue;
                }

                int budgetBefore = settings.TroopsConvertibleToday;
                ExchangeClanTroops(
                    party.LeaderHero,
                    party.MemberRoster,
                    element.Character,
                    Math.Min(-delta, element.Number - element.WoundedNumber),
                    false,
                    missing: missing);

                if (settings.TroopsConvertibleToday < budgetBefore)
                {
                    converted = true;
                    break;
                }
            }

            if (!converted)
            {
                return;
            }
        }
    }

    private void ExchangeClanTroops(
        Hero? owner,
        TroopRoster? roster,
        CharacterObject troop,
        int count,
        bool fireEvent,
        Settlement? settlement = null,
        Dictionary<FormationClass, int>? missing = null)
    {
        if (SubModule.PartySettingsManager is null)
        {
            return;
        }

        if (owner?.PartyBelongedTo?.Party == null && settlement == null)
        {
            return;
        }

        if (!SubModule.PartySettingsManager.IsSettlementAutomationEligible(owner)
            && (settlement is null
                || !SubModule.PartySettingsManager.IsGarrisonManageable(settlement)))
        {
            return;
        }

        if (roster == null
            || troop is null
            || troop.IsHero
            || roster.GetTroopCount(troop) < count
            || count <= 0)
        {
            return;
        }

        PartyBase party;
        PartyAiEntitySettings heroSettings;
        PAICustomTemplate? template;
        if (settlement != null)
        {
            if (settlement.Town?.GarrisonParty?.Party is not PartyBase garrisonParty)
            {
                return;
            }

            party = garrisonParty;
            heroSettings = SubModule.PartySettingsManager.Settings(settlement);
            template = heroSettings.PartyTemplate;
        }
        else
        {
            party = owner!.PartyBelongedTo!.Party;
            heroSettings = SubModule.PartySettingsManager.Settings(owner);
            template = heroSettings.PartyTemplate;
        }

        if (template == null || party.MemberRoster != roster)
        {
            return;
        }

        // A deserialized template can hold a null Troops list; treat it
        // as an empty template instead of crashing the exchange.
        List<CharacterObject> templateTroops = template.Troops?
            .Where(t => t != null && !t.IsHero && t != troop && !Recruitment.IsOverMaxTier(t, heroSettings.MaxTroopTier))
            .ToList() ?? new();
        if (templateTroops.Count == 0)
            return;

        if (heroSettings.TroopsConvertibleToday <= 0)
        {
            return;
        }

        bool isCaravan = settlement == null && party.MobileParty?.IsCaravan == true;

        while (count > 0 && heroSettings.TroopsConvertibleToday > 0 && templateTroops.Count > 0)
        {
            CharacterObject? replacement;
            int amount;
            bool elite = Recruitment.IsEliteTroop(troop);
            if (missing != null)
            {
                // For rebalancing, require a definite destination. Re-evaluate after each batch.
                var candidates = templateTroops.Where(t => t.Tier >= troop.Tier
                    && Needed(t, template, missing) > 0).ToList();
                replacement = DetermineReplacement(candidates, troop.Tier, elite);
                if (replacement == null)
                    return;
                amount = Needed(replacement, template, missing);
            }
            else
            {
                PartyComposition comp = Recruitment.GetPartyComposition(party, heroSettings, troop);
                var eligible = templateTroops.Where(t => ImprovesComposition(t, comp, heroSettings)).ToList();
                replacement = DetermineReplacement(eligible.Where(t =>
                    Recruitment.ShouldRecruit(comp, heroSettings, t, party)).ToList(), troop.Tier, elite);
                replacement ??= DetermineReplacement(eligible.Where(t =>
                    Recruitment.ShouldRecruit(comp, heroSettings, t, party, false)).ToList(), troop.Tier, elite);
                if (replacement == null && (template.Troops?.Contains(troop) != true
                    || Recruitment.IsOverMaxTier(troop, heroSettings.MaxTroopTier)))
                    replacement = DetermineReplacement(templateTroops, troop.Tier, elite);
                if (replacement == null)
                    return;

                var targets = Recruitment.UpgradeTargets(replacement, true, template)
                    .Select(c => c.DefaultFormationClass.FallbackClass()).Distinct();
                amount = Math.Max(1, targets.Sum(t => Math.Max(0,
                    (int)Math.Floor((heroSettings.Composition[t] - comp[t]) * party.PartySizeLimit))));
            }
            amount = Math.Min(amount, Math.Min(count, heroSettings.TroopsConvertibleToday));

            int costDifference = 0;
            if (settlement == null)
            {
                var wageModel = Campaign.Current?.Models?.PartyWageModel;
                if (wageModel is null || owner is null)
                {
                    return;
                }

                int troopCost = wageModel
                    .GetTroopRecruitmentCost(troop, owner)
                    .RoundedResultNumber;
                int replacementCost = wageModel
                    .GetTroopRecruitmentCost(replacement, owner)
                    .RoundedResultNumber;
                if (troopCost < 0)
                    return;
                if (replacementCost < 0)
                {
                    templateTroops.Remove(replacement);
                    continue;
                }

                // A conversion is not a sale. Downgrading a caravan guard creates no trade income.
                costDifference = isCaravan
                    ? CaravanBudget.ConversionCost(troopCost, replacementCost)
                    : replacementCost - troopCost;

                if (costDifference > 0)
                {
                    int availableGold = isCaravan
                        ? CaravanBudget.Spendable(party.MobileParty!.PartyTradeGold)
                        : Math.Max(0, owner.Gold);
                    amount = Math.Min(amount, availableGold / costDifference);
                    if (amount <= 0)
                    {
                        // Try another eligible stack without charging or using a daily conversion.
                        templateTroops.Remove(replacement);
                        continue;
                    }
                }
            }

            roster.RemoveTroop(troop, amount);
            roster.AddToCounts(replacement, amount);
            roster.RemoveZeroCounts();
            count -= amount;
            heroSettings.DeductTroopsConvertibleToday(amount);

            if (isCaravan && costDifference > 0)
            {
                GiveGoldAction.ApplyForPartyToCharacter(party, null, costDifference * amount, disableNotification: true);
            }
            else if (owner != null && settlement == null && costDifference > 0)
            {
                GiveGoldAction.ApplyBetweenCharacters(owner, null, costDifference * amount, disableNotification: true);
            }
            else if (!isCaravan && owner != null && settlement == null && costDifference < 0)
            {
                int refund = (int)Math.Min(int.MaxValue - Math.Max(0, owner.Gold), -(long)costDifference * amount);
                GiveGoldAction.ApplyBetweenCharacters(null, owner, refund, disableNotification: true);
            }

            if (missing != null)
                return;

            if (fireEvent && owner is not null)
            {
                _firingEvent = true;
                try
                {
                    CampaignEventDispatcher.Instance.OnTroopRecruited(owner, null, null, replacement, amount);
                }
                finally
                {
                    _firingEvent = false;
                }
            }
        }
    }

    private static bool ImprovesComposition(
        CharacterObject candidate,
        PartyComposition composition,
        PartyAiEntitySettings settings)
    {
        float occupiedRatio = composition.GetTotal();
        if (occupiedRatio <= 0f)
        {
            return true;
        }

        return Recruitment.UpgradeTargets(candidate, true, settings.PartyTemplate)
            .Select(target => target.DefaultFormationClass.FallbackClass())
            .Distinct()
            .Any(formation => composition[formation]
                < settings.Composition[formation] * occupiedRatio);
    }

    private static int Needed(CharacterObject troop, PAICustomTemplate template,
        Dictionary<FormationClass, int> missing)
    {
        var targets = Recruitment.UpgradeTargets(troop, true, template)
            .Select(t => t.DefaultFormationClass.FallbackClass()).Distinct().Take(2).ToArray();
        return targets.Length == 1 && missing.TryGetValue(targets[0], out int count) ? count : 0;
    }

    private static CharacterObject? DetermineReplacement(List<CharacterObject> candidates, int tier, bool elite)
    {
        if (candidates.Count == 0)
            return null;

        // Keep the original preference for matching lineage, then nearest tier (lower on ties).
        var best = candidates.GroupBy(t => (Mismatch: Recruitment.IsEliteTroop(t) != elite, t.Tier))
            .OrderBy(g => g.Key.Mismatch)
            .ThenBy(g => Math.Abs(g.Key.Tier - tier))
            .ThenBy(g => g.Key.Tier)
            .First();
        return Extensions.GetRandomElement(best.ToList());
    }
}
