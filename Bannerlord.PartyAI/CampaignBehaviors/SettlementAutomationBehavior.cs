using Bannerlord.PartyAI.Domain;
using Bannerlord.PartyAI.Models;
using Bannerlord.PartyAI.Patches;
using HarmonyLib;
using System;
using System.Collections.Generic;
using System.Reflection;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.CampaignBehaviors;

internal sealed class SettlementAutomationBehavior : CampaignBehaviorBase
{
    private static readonly MethodInfo? UpgradeReadyTroopsMethod = AccessTools.Method(
        typeof(PartyUpgraderCampaignBehavior),
        "UpgradeReadyTroops");

    private readonly PartyAITroopRecruiter _troopRecruiter;
    private bool _lockWarningShown;

    internal SettlementAutomationBehavior(PartyAITroopRecruiter troopRecruiter)
    {
        _troopRecruiter = troopRecruiter;
    }

    public override void RegisterEvents()
    {
        CampaignEvents.AfterSettlementEntered.AddNonSerializedListener(this, OnSettlementEntered);
        CampaignEvents.OnLootDistributedToPartyEvent.AddNonSerializedListener(this, OnLootDistributedToParty);
    }

    public override void SyncData(IDataStore dataStore)
    {
    }

    private void OnSettlementEntered(MobileParty party, Settlement settlement, Hero hero)
    {
        Hero? leader = party?.LeaderHero;
        if (SubModule.PartySettingsManager is null
            || party?.Party is null
            || leader is null
            || settlement is null
            || (!settlement.IsTown && !settlement.IsVillage)
            || settlement.IsUnderSiege
            || settlement.IsRaided
            || settlement.IsUnderRaid
            || !SubModule.PartySettingsManager.IsSettlementAutomationEligible(leader))
        {
            return;
        }

        PartyAiEntitySettings settings = SubModule.PartySettingsManager.Settings(leader);
        if (settings.SettlementAutomation == SettlementAutomationLevel.Off)
        {
            return;
        }

        int recruited = Recruit(party, settlement, settings);
        int upgraded = 0;
        int balanced = 0;
        int equipped = 0;
        HashSet<string>? lockedItems = null;

        if (settings.SettlementAutomation >= SettlementAutomationLevel.RecruitAndUpgrade)
        {
            lockedItems = ReadLocks(party);
            upgraded = UpgradeReadyTroops(party, lockedItems);
        }

        if (settings.SettlementAutomation == SettlementAutomationLevel.Full)
        {
            if (PartyAITroopRecruiter.IsTroopConversionAllowedForParty(party))
            {
                balanced = _troopRecruiter.BalancePartyNow(party, settings);
            }

            if (settings.ShouldEquipHeroes)
                equipped = HeroEquipmentOptimizer.OptimizeParty(party, lockedItems);
        }

        if (party == MobileParty.MainParty
            && (recruited > 0 || upgraded > 0 || balanced > 0 || equipped > 0))
        {
            DisplayAutomationResult(recruited, upgraded, balanced, equipped);
        }
    }

    private static int Recruit(
        MobileParty party,
        Settlement settlement,
        PartyAiEntitySettings settings)
    {
        if (!settings.AllowRecruitment)
        {
            return 0;
        }

        if (!settings.RecruitFromEnemySettlements
            && party.MapFaction is not null
            && settlement.MapFaction is not null
            && FactionManager.IsAtWarAgainstFaction(party.MapFaction, settlement.MapFaction))
        {
            return 0;
        }

        RecruitmentCampaignBehavior? behavior = Campaign.Current?
            .GetCampaignBehavior<RecruitmentCampaignBehavior>();
        if (behavior is null)
        {
            return 0;
        }

        return RecruitmentCampaignBehaviorPatches.RecruitEligibleVolunteers(
            behavior,
            party,
            settlement,
            settings);
    }

    private HashSet<string>? ReadLocks(MobileParty party)
    {
        if (party != MobileParty.MainParty)
            return null;
        if (HeroEquipmentOptimizer.TryGetLockedItemIds(party, out var locks))
        {
            _lockWarningShown = false;
            return locks;
        }

        if (!_lockWarningShown)
        {
            _lockWarningShown = true;
            var warning = new TextObject("{=PAI_LOCKS_UNAVAILABLE}Inventory locks unavailable. Skipped automatic gear changes and item-based upgrades for your party.");
            TaleWorlds.Library.InformationManager.DisplayMessage(new(warning.ToString(), TaleWorlds.Library.Colors.Yellow));
        }
        return null;
    }

    private static int UpgradeReadyTroops(MobileParty party, HashSet<string>? lockedItems)
    {
        if (party == MobileParty.MainParty)
        {
            return PlayerTroopUpgrader.UpgradeReadyTroops(lockedItems);
        }

        if (UpgradeReadyTroopsMethod is null)
        {
            return 0;
        }

        PartyUpgraderCampaignBehavior? behavior = Campaign.Current?
            .GetCampaignBehavior<PartyUpgraderCampaignBehavior>();
        if (behavior is null)
        {
            return 0;
        }

        try
        {
            UpgradeReadyTroopsMethod.Invoke(behavior, [party.Party]);
        }
        catch (Exception ex) when (ex is TargetInvocationException
            or ArgumentException
            or TargetParameterCountException
            or MemberAccessException)
        {
            return 0;
        }

        return 0;
    }

    private void OnLootDistributedToParty(PartyBase winnerParty, PartyBase defeatedParty, ItemRoster lootedItems)
    {
        MobileParty? party = winnerParty?.MobileParty;
        Hero? leader = party?.LeaderHero;
        if (SubModule.PartySettingsManager is null
            || party is null
            || leader is null
            || !SubModule.PartySettingsManager.IsSettlementAutomationEligible(leader))
        {
            return;
        }

        PartyAiEntitySettings settings = SubModule.PartySettingsManager.Settings(leader);
        if (settings.ShouldEquipHeroes)
        {
            int equipped = HeroEquipmentOptimizer.OptimizeParty(party, ReadLocks(party));
            if (party == MobileParty.MainParty && equipped > 0)
            {
                DisplayAutomationResult(0, 0, 0, equipped);
            }
        }
    }

    private static void DisplayAutomationResult(int recruited, int upgraded, int balanced, int equipped)
    {
        var changes = new List<string>();
        void Add(int count, string label)
        {
            if (count > 0)
                changes.Add(new TextObject(label).SetTextVariable("COUNT", count).ToString());
        }
        Add(recruited, "{=PAI_DONE_RECRUIT}Recruited {COUNT}");
        Add(upgraded, "{=PAI_DONE_UPGRADE}Upgraded {COUNT}");
        Add(balanced, "{=PAI_DONE_BALANCE}Converted {COUNT}");
        Add(equipped, "{=PAI_DONE_EQUIP}Gear slots improved: {COUNT}");
        if (changes.Count > 0)
            TaleWorlds.Library.InformationManager.DisplayMessage(new(string.Join(" · ", changes)));
    }
}
