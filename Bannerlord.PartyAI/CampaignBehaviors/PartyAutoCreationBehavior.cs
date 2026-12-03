using Bannerlord.PartyAI.Domain;
using Bannerlord.PartyAI.Models;
using Helpers;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Party.PartyComponents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.CampaignBehaviors;

public class PartyAutoCreationBehavior : CampaignBehaviorBase
{
    private bool _autoCreateClanParties;
    private int _autoCreateClanPartiesMax;
    private List<Hero> _autoCreateClanPartiesRoster;
    private bool _autoCreateClanCaravans;
    private int _autoCreateClanCaravansMax;
    private int _autoCreateClanCaravansGoldReserve;
    private bool _autoCreateEliteCaravans;

    public PartyAutoCreationBehavior()
    {
        _autoCreateClanParties = false;
        _autoCreateClanPartiesMax = 0;
        _autoCreateClanPartiesRoster = new List<Hero>();
        _autoCreateClanCaravans = false;
        _autoCreateClanCaravansMax = 1;
        _autoCreateClanCaravansGoldReserve = 30000;
        _autoCreateEliteCaravans = false;
    }

    public bool AutoCreateClanParties => _autoCreateClanParties;

    public int AutoCreateClanPartiesMax => _autoCreateClanPartiesMax;

    public ReadOnlyCollection<Hero> AutoCreateClanPartiesRoster => _autoCreateClanPartiesRoster.AsReadOnly();
    public bool AutoCreateClanCaravans => _autoCreateClanCaravans;
    public int AutoCreateClanCaravansMax => _autoCreateClanCaravansMax;
    public int AutoCreateClanCaravansGoldReserve => _autoCreateClanCaravansGoldReserve;
    public bool AutoCreateEliteCaravans => _autoCreateEliteCaravans;

    public override void RegisterEvents()
    {
        CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, OnDailyTick);
    }

    public override void SyncData(IDataStore dataStore)
    {
        dataStore.SyncData("AutoCreateClanParties", ref _autoCreateClanParties);
        dataStore.SyncData("AutoCreateClanPartiesMax", ref _autoCreateClanPartiesMax);
        dataStore.SyncData("AutoCreateClanPartiesRoster", ref _autoCreateClanPartiesRoster);
        _autoCreateClanPartiesRoster ??= new List<Hero>();
        if (!dataStore.SyncData("AutoCreateClanCaravans", ref _autoCreateClanCaravans) && dataStore.IsLoading)
        {
            _autoCreateClanCaravans = false;
        }
        if (!dataStore.SyncData("AutoCreateClanCaravansMax", ref _autoCreateClanCaravansMax) && dataStore.IsLoading)
        {
            _autoCreateClanCaravansMax = 1;
        }
        if (!dataStore.SyncData("AutoCreateClanCaravansGoldReserve", ref _autoCreateClanCaravansGoldReserve) && dataStore.IsLoading)
        {
            _autoCreateClanCaravansGoldReserve = 30000;
        }
        if (!dataStore.SyncData("AutoCreateEliteCaravans", ref _autoCreateEliteCaravans) && dataStore.IsLoading)
        {
            _autoCreateEliteCaravans = false;
        }
        _autoCreateClanCaravansMax = Math.Max(0, _autoCreateClanCaravansMax);
        _autoCreateClanCaravansGoldReserve = Math.Max(0, _autoCreateClanCaravansGoldReserve);
    }

    public void UpdateSettings(
        bool autoCreateClanParties,
        int autoCreateClanPartiesMax,
        List<Hero> autoCreateClanPartiesRoster,
        bool autoCreateClanCaravans,
        int autoCreateClanCaravansMax,
        int autoCreateClanCaravansGoldReserve,
        bool autoCreateEliteCaravans)
    {
        _autoCreateClanParties = autoCreateClanParties;
        _autoCreateClanPartiesMax = autoCreateClanPartiesMax;
        _autoCreateClanPartiesRoster = autoCreateClanPartiesRoster ?? new();
        _autoCreateClanCaravans = autoCreateClanCaravans;
        _autoCreateClanCaravansMax = Math.Max(0, autoCreateClanCaravansMax);
        _autoCreateClanCaravansGoldReserve = Math.Max(0, autoCreateClanCaravansGoldReserve);
        _autoCreateEliteCaravans = autoCreateEliteCaravans;
    }

    private void OnDailyTick()
    {
        RemoveUnsuitableHeroesFromRoster();
        ImplementAutoCreateClanParties();
        ImplementAutoCreateClanCaravan();
    }

    private void RemoveUnsuitableHeroesFromRoster()
    {
        for (int i = _autoCreateClanPartiesRoster.Count - 1; i >= 0; i--)
        {
            var hero = _autoCreateClanPartiesRoster[i];

            // A null entry can come from a corrupt save (hero failed to
            // resolve); drop it instead of crashing the daily tick.
            if (hero is null || hero.IsDead || hero.IsDisabled)
            {
                _autoCreateClanPartiesRoster.RemoveAt(i);
            }
        }
    }

    private void ImplementAutoCreateClanParties()
    {
        if (!_autoCreateClanParties
            || Clan.PlayerClan is null
            || Hero.MainHero is null
            || Hero.MainHero.IsPrisoner)
        {
            return;
        }

        if (_autoCreateClanPartiesMax > 0
            && ActiveClanParties(Clan.PlayerClan).Count() >= _autoCreateClanPartiesMax)
        {
            return;
        }

        while (Clan.PlayerClan.WarPartyComponents.Count < Clan.PlayerClan.WarPartyLimit)
        {
            IEnumerable<Hero> eligibleLeadersQuery = Clan.PlayerClan.Heroes
                .Where(h => h is not null && !h.IsDisabled)
                .Union(Clan.PlayerClan.Companions.Where(h => h is not null))
                .Where(h => h.IsActive
                    && h.IsAlive
                    && !h.IsReleased
                    && !h.IsFugitive
                    && !h.IsPrisoner
                    && !h.IsChild
                    && !h.IsWounded
                    && h != Hero.MainHero
                    && h.CanLeadParty()
                    && !h.IsPartyLeader
                    && h.GovernorOf == null
                    && h.PartyBelongedTo == null
                    && !(h.CurrentSettlement?.IsUnderSiege ?? false));

            if (_autoCreateClanPartiesRoster.Count > 0)
            {
                eligibleLeadersQuery = eligibleLeadersQuery.Where(_autoCreateClanPartiesRoster.Contains);
            }

            Hero? leader = eligibleLeadersQuery
                .OrderByDescending(WarPartyLeaderScore)
                .FirstOrDefault();
            if (leader is null)
            {
                return;
            }

            Settlement? settlement = Navigation.FindNearestSettlement(leader.GetMapPoint());
            MobileParty? newParty = MobilePartyHelper.CreateNewClanMobileParty(leader, Clan.PlayerClan);
            if (newParty is null)
            {
                return;
            }

            InformationManager.DisplayMessage(
                new InformationMessage(
                    new TextObject("{=PAIJPxU5978}{HERO} has created a new party near {SETTLEMENT}")
                        .SetTextVariable("HERO", leader.Name)
                        .SetTextVariable("SETTLEMENT", settlement?.Name)
                        .ToString(), Colors.Gray));

            if (_autoCreateClanPartiesMax > 0
                && ActiveClanParties(Clan.PlayerClan).Count() >= _autoCreateClanPartiesMax)
            {
                break;
            }
        }
    }

    private IEnumerable<WarPartyComponent> ActiveClanParties(Clan c)
        => c.WarPartyComponents.Where(p => p.MobileParty != MobileParty.MainParty);

    private void ImplementAutoCreateClanCaravan()
    {
        if (!_autoCreateClanCaravans
            || Clan.PlayerClan is null
            || Hero.MainHero is null
            || Hero.MainHero.IsPrisoner
            || Campaign.Current?.Models?.CaravanModel is null)
        {
            return;
        }

        int activeCaravans = Hero.MainHero.OwnedCaravans.Count(component =>
            component?.MobileParty?.IsActive == true);
        if (_autoCreateClanCaravansMax > 0
            && activeCaravans >= _autoCreateClanCaravansMax)
        {
            return;
        }

        (Hero Leader, Settlement Town)? chosen = SelectCaravanCandidate();
        if (!chosen.HasValue)
        {
            return;
        }

        Hero leader = chosen.Value.Leader;
        Settlement settlement = chosen.Value.Town;
        if (settlement.Culture is null)
        {
            return;
        }

        bool naval = false;
        PartyTemplateObject? template = null;
        if (settlement.HasPort)
        {
            template = CaravanHelper.GetRandomCaravanTemplate(
                settlement.Culture,
                _autoCreateEliteCaravans,
                isLand: false);
            if (template is not null)
            {
                naval = true;
            }
        }

        if (template is null)
        {
            naval = false;
            template = CaravanHelper.GetRandomCaravanTemplate(
                settlement.Culture,
                _autoCreateEliteCaravans,
                isLand: true);
        }

        if (template is null)
        {
            return;
        }

        int cost = Campaign.Current.Models.CaravanModel.GetCaravanFormingCost(
            _autoCreateEliteCaravans,
            naval);
        if (Hero.MainHero.Gold - cost < _autoCreateClanCaravansGoldReserve)
        {
            return;
        }

        if (leader.PartyBelongedTo is null && leader.CurrentSettlement is not null)
        {
            LeaveSettlementAction.ApplyForCharacterOnly(leader);
        }

        MobileParty? caravanParty = CaravanPartyComponent.CreateCaravanParty(
            Hero.MainHero,
            settlement,
            template,
            isInitialSpawn: false,
            leader,
            caravanItems: null,
            _autoCreateEliteCaravans);
        if (caravanParty is null)
        {
            return;
        }

        GiveGoldAction.ApplyForCharacterToSettlement(
            Hero.MainHero,
            settlement,
            cost,
            disableNotification: true);

        if (SubModule.PartySettingsManager is not null)
        {
            SubModule.PartySettingsManager.ManageCaravans = true;
            PartyAiEntitySettings settings = SubModule.PartySettingsManager.Settings(leader);
            settings.SettlementAutomation = SettlementAutomationLevel.Full;
            if (settings.PartyTemplate is null)
            {
                string cultureTemplateId = BuiltinTemplateCatalog.CultureTemplateId(settlement.Culture.StringId);
                PAICustomTemplate? cultureTemplate = SubModule.PartySettingsManager.AllTemplates
                    .FirstOrDefault(candidate => candidate.SourceId == cultureTemplateId);
                if (cultureTemplate is not null)
                {
                    settings.SetPartyTemplate(cultureTemplate);
                }
            }
        }

        TextObject message = new(
            "{=PAI_AUTO_CARAVAN_CREATED}{HERO} formed an automatically managed caravan in {SETTLEMENT} for {COST}{GOLD_ICON}.");
        message.SetTextVariable("HERO", leader.Name);
        message.SetTextVariable("SETTLEMENT", settlement.Name);
        message.SetTextVariable("COST", cost);
        InformationManager.DisplayMessage(new InformationMessage(message.ToString(), Colors.Gray));
    }

    private (Hero Leader, Settlement Town)? SelectCaravanCandidate()
    {
        List<(Hero Leader, Settlement Town)> candidates = new();
        HashSet<Hero> seen = new();
        MobileParty? mainParty = MobileParty.MainParty;

        // Source 1: Eligible non-role companions/heroes inside MainParty when MainParty is in a safe town.
        if (mainParty?.MemberRoster is not null
            && mainParty.MapEvent is null
            && mainParty.CurrentSettlement is Settlement mainTown
            && IsSafeCaravanTown(mainTown))
        {
            foreach (var element in mainParty.MemberRoster.GetTroopRoster())
            {
                Hero? hero = element.Character?.HeroObject;
                if (hero is not null
                    && seen.Add(hero)
                    && IsEligibleCaravanLeader(hero, mainParty)
                    && !IsReservedForWarParty(hero))
                {
                    candidates.Add((hero, mainTown));
                }
            }
        }

        // Source 2: Idle eligible clan heroes/companions already staying in safe towns.
        foreach (Hero hero in Clan.PlayerClan.Heroes.Concat(Clan.PlayerClan.Companions))
        {
            if (hero is null
                || !seen.Add(hero)
                || hero.PartyBelongedTo is not null
                || hero.CurrentSettlement is not Settlement idleTown
                || !IsSafeCaravanTown(idleTown)
                || !IsEligibleCaravanLeader(hero, mainParty)
                || IsReservedForWarParty(hero))
            {
                continue;
            }

            candidates.Add((hero, idleTown));
        }

        if (candidates.Count == 0)
        {
            return null;
        }

        return candidates
            .OrderByDescending(candidate => CaravanLeaderScore(candidate.Leader))
            .ThenByDescending(candidate => candidate.Town.Town?.Prosperity ?? 0f)
            .First();
    }

    private bool IsReservedForWarParty(Hero hero)
    {
        return _autoCreateClanParties
            && _autoCreateClanPartiesRoster.Count > 0
            && _autoCreateClanPartiesRoster.Contains(hero);
    }

    private static bool IsSafeCaravanTown(Settlement? settlement)
    {
        return settlement is not null
            && settlement.IsTown
            && settlement.Town is not null
            && settlement.Culture is not null
            && !settlement.IsUnderSiege
            && settlement.Party?.MapEvent is null
            && Hero.MainHero?.MapFaction is not null
            && settlement.MapFaction is not null
            && !FactionManager.IsAtWarAgainstFaction(Hero.MainHero.MapFaction, settlement.MapFaction);
    }

    private static bool IsEligibleCaravanLeader(Hero? hero, MobileParty? mainParty)
    {
        if (hero is null
            || !hero.IsAlive
            || !hero.IsActive
            || hero == Hero.MainHero
            || hero.Clan != Clan.PlayerClan
            || hero.GovernorOf is not null
            || hero.IsPrisoner
            || hero.IsDisabled
            || hero.IsWounded
            || hero.IsChild
            || hero.IsFugitive
            || hero.IsReleased
            || hero.IsPartyLeader
            || !hero.CanLeadParty())
        {
            return false;
        }

        if (hero.PartyBelongedTo == mainParty
            && mainParty is not null
            && mainParty.GetHeroPartyRoles(hero)?.Count > 0)
        {
            return false;
        }

        return true;
    }

    private static int WarPartyLeaderScore(Hero hero)
    {
        return hero.GetSkillValue(DefaultSkills.Leadership) * 3
            + hero.GetSkillValue(DefaultSkills.Tactics) * 2
            + hero.GetSkillValue(DefaultSkills.Steward);
    }

    private static int CaravanLeaderScore(Hero hero)
    {
        return hero.GetSkillValue(DefaultSkills.Trade) * 3
            + hero.GetSkillValue(DefaultSkills.Scouting) * 2
            + hero.GetSkillValue(DefaultSkills.Tactics)
            + hero.GetSkillValue(DefaultSkills.Riding);
    }
}
