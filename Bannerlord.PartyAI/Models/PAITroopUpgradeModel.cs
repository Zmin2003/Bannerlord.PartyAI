using Bannerlord.PartyAI.Domain;
using Bannerlord.PartyAI.Domain.Models;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;

namespace Bannerlord.PartyAI.Models;

internal class PAITroopUpgradeModel : PartyTroopUpgradeModel
{
    public override bool DoesPartyHaveRequiredItemsForUpgrade(PartyBase party, CharacterObject upgradeTarget)
    {
        if (party is null || !IsPartyManaged(party) || (Hero.MainHero is not null && Hero.MainHero.Equals(party.Owner)))
        {
            return BaseModel.DoesPartyHaveRequiredItemsForUpgrade(party, upgradeTarget);
        }

        // Only managed AI parties receive the mod’s item exemption.
        return true;
    }

    public override float GetUpgradeChanceForTroopUpgrade(PartyBase party, CharacterObject troop, int upgradeTargetIndex)
    {
        if (party is null || troop is null)
        {
            return 0f;
        }

        if (!IsPartyManaged(party))
        {
            return BaseModel.GetUpgradeChanceForTroopUpgrade(party, troop, upgradeTargetIndex);
        }

        if (troop.UpgradeTargets is null
            || upgradeTargetIndex < 0
            || upgradeTargetIndex >= troop.UpgradeTargets.Length)
        {
            return 0f;
        }

        CharacterObject? upgradeTarget = troop.UpgradeTargets[upgradeTargetIndex];
        if (upgradeTarget is null || !CanFundCaravanUpgrade(party, troop, upgradeTarget))
        {
            return 0f;
        }

        PartyAiEntitySettings heroSettings;
        if (party.MobileParty.IsGarrison)
        {
            heroSettings = SubModule.PartySettingsManager.Settings(party.MobileParty.CurrentSettlement);
        }
        else
        {
            heroSettings = SubModule.PartySettingsManager.Settings(party.LeaderHero);
        }

        PartyComposition comp = Recruitment.GetPartyComposition(party, heroSettings, troop);

        if (heroSettings.MaxTroopTier > 0 && upgradeTarget.Tier > heroSettings.MaxTroopTier)
        {
            return 0f;
        }

        if (Recruitment.ShouldRecruit(comp, heroSettings, upgradeTarget, party))
        {
            return 1f;
        }

        for (int i = 0; i < troop.UpgradeTargets.Length; i++)
        {
            if (i == upgradeTargetIndex)
            {
                continue;
            }

            CharacterObject? siblingTarget = troop.UpgradeTargets[i];
            if (siblingTarget is not null
                && CanFundCaravanUpgrade(party, troop, siblingTarget)
                && Recruitment.ShouldRecruit(comp, heroSettings, siblingTarget, party))
            {
                return 0f;
            }
        }

        if (heroSettings.PartyTemplate?.Troops?.Contains(upgradeTarget) ?? true)
        {
            var newTargets = Recruitment.UpgradeTargets(upgradeTarget, true, heroSettings.PartyTemplate)
                .ConvertAll(c => c.DefaultFormationClass.FallbackClass())
                .Distinct();
            var currentTargets = Recruitment.UpgradeTargets(troop, true, heroSettings.PartyTemplate)
                .ConvertAll(c => c.DefaultFormationClass.FallbackClass())
                .Distinct();
            if (new HashSet<FormationClass>(newTargets).SetEquals(currentTargets))
            {
                return 1f;
            }
        }

        return 0f;
    }

    public override bool IsTroopUpgradeable(PartyBase party, CharacterObject character)
    {
        bool result = BaseModel.IsTroopUpgradeable(party, character);

        // Never disable manual player upgrades in the vanilla Party screen;
        // PlayerTroopUpgrader applies template/composition rules during auto-upgrade.
        if (!result
            || party is null
            || party == PartyBase.MainParty
            || character?.UpgradeTargets is null
            || !IsPartyManaged(party))
        {
            return result;
        }

        for (int i = 0; i < character.UpgradeTargets.Length; i++)
        {
            if (GetUpgradeChanceForTroopUpgrade(party, character, i) > 0f)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsPartyManaged(PartyBase party)
    {
        if (party is null || SubModule.PartySettingsManager is null)
        {
            return false;
        }

        MobileParty? mobileParty = party.MobileParty;
        if (mobileParty is null)
        {
            return false;
        }

        if (mobileParty.IsGarrison)
        {
            return SubModule.PartySettingsManager.IsGarrisonManageable(mobileParty.CurrentSettlement);
        }

        if (mobileParty == MobileParty.MainParty)
        {
            PartyAiEntitySettings settings = SubModule.PartySettingsManager.Settings(Hero.MainHero);
            return settings.SettlementAutomation >= SettlementAutomationLevel.RecruitAndUpgrade;
        }

        return SubModule.PartySettingsManager.IsManageable(party.LeaderHero);
    }

    private bool CanFundCaravanUpgrade(PartyBase party, CharacterObject troop, CharacterObject target)
    {
        if (party.MobileParty?.IsCaravan != true)
            return true;

        // Native upgrades are batched. Check the entire XP-eligible stack before offering it.
        int index = party.MemberRoster?.FindIndexOfTroop(troop) ?? -1;
        if (index < 0 || party.MemberRoster == null)
            return false;
        var stack = party.MemberRoster.GetElementCopyAtIndex(index);
        int xpCost = BaseModel.GetXpCostForUpgrade(party, troop, target);
        int count = xpCost > 0 ? System.Math.Min(stack.Number, stack.Xp / xpCost) : stack.Number;
        int cost = BaseModel.GetGoldCostForUpgrade(party, troop, target).RoundedResultNumber;
        return CaravanBudget.CanSpend(party.MobileParty.PartyTradeGold, cost, count);
    }

    #region Pass-through overrides
    public override bool CanPartyUpgradeTroopToTarget(PartyBase party, CharacterObject character, CharacterObject target)
    {
        return BaseModel.CanPartyUpgradeTroopToTarget(party, character, target)
            && (party?.MobileParty?.IsCaravan != true || !IsPartyManaged(party)
                || CanFundCaravanUpgrade(party, character, target));
    }

    public override bool DoesPartyHaveRequiredPerksForUpgrade(PartyBase party, CharacterObject character, CharacterObject upgradeTarget, out PerkObject requiredPerk)
    {
        return BaseModel.DoesPartyHaveRequiredPerksForUpgrade(party, character, upgradeTarget, out requiredPerk);
    }

    public override ExplainedNumber GetGoldCostForUpgrade(PartyBase party, CharacterObject characterObject, CharacterObject upgradeTarget)
    {
        return BaseModel.GetGoldCostForUpgrade(party, characterObject, upgradeTarget);
    }

    public override int GetSkillXpFromUpgradingTroops(PartyBase party, CharacterObject troop, int numberOfTroops)
    {
        return BaseModel.GetSkillXpFromUpgradingTroops(party, troop, numberOfTroops);
    }

    public override int GetXpCostForUpgrade(PartyBase party, CharacterObject characterObject, CharacterObject upgradeTarget)
    {
        return BaseModel.GetXpCostForUpgrade(party, characterObject, upgradeTarget);
    }
    #endregion
}
