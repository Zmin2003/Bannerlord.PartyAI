using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Conversation;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Localization;

namespace Bannerlord.PartyAI.ViewModels.Dialogs;

internal sealed class CreateOrder
{
    private readonly Hero _hero;
    private readonly Action<PartyAiOrder> _onSelected;

    private CreateOrder(Hero hero, Action<PartyAiOrder> onSelected)
    {
        _hero = hero;
        _onSelected = onSelected;
    }

    private readonly string _titleText = new TextObject("{=PAIUq8Q1n8k}Choose which type of order to add").ToString();
    private readonly string _landpatrolText = new TextObject("{=PAIaOu88dqT}Patrol an area").ToString();
    private readonly string _visitText = new TextObject("{=PAIIL6JG6Na}Visit a settlement").ToString();
    private readonly string _escortText = new TextObject("{=PAI1Et6heEa}Escort a party").ToString();
    private readonly string _recruitText = new TextObject("{=PAIyzzBSM4P}Recruit").ToString();
    private readonly string _recruitHint = new TextObject("{=PAIHJFAtbk8}Order the party leader to only focus on recruiting troops. If they have an assigned troop template, they will only visit settlements that offer those troops. Keep in mind these settlements may be far away.").ToString();
    private readonly string _stayInSettlementText = new TextObject("{=PAIOzsG1s1J}Stay in a settlement").ToString();
    private readonly string _landpatrolHintText = new TextObject("{=PAIAreaPatrolHint}Patrol an area around the target settlement.").ToString();
    private readonly string _visitHintText = new TextObject("{=PAIljAEpAKF}Visit a settlement but don't stay there.").ToString();
    private readonly string _escortHintText = new TextObject("{=PAIEI3gTLMP}Escort a party").ToString();
    private readonly string _stayInSettlementHintText = new TextObject("{=PAIVeQlQhCC}Stay in the settlement. Will not defend the settlement if it is under siege and the party is outside the walls.").ToString();
    private readonly string _besiegeText = new TextObject("{=PAIgXDbzpdD}Besiege a settlement").ToString();
    private readonly string _besiegeHintText = new TextObject("{=PAIzxQXNul8}The party or army will besiege the target settlement. The order will be cleared upon capturing the city or by the attacking army being defeated.").ToString();
    private readonly string _defendText = new TextObject("{=PAIgNGL6W5j}Defend a settlement").ToString();
    private readonly string _defendHintText = new TextObject("{=PAITZmUFJSB}Defend a town or castle and make supply trips when needed.").ToString();

    internal static void Show(Hero? hero, Action<PartyAiOrder> onSelected, bool allowRecruitment, bool allowSieging, bool fallback = false)
    {
        if (hero is null || hero == Hero.MainHero)
        {
            return;
        }

        new CreateOrder(hero, onSelected).ChooseType(allowRecruitment, allowSieging, fallback);
    }

    private void ChooseType(bool allowRecruitment, bool allowSieging, bool fallback)
    {
        List<InquiryElement> list = new();

        list.Add(new InquiryElement(new PartyAiOrder(PartyAiOrderType.PatrolAroundPoint), _landpatrolText, null, true, _landpatrolHintText));
        list.Add(new InquiryElement(new PartyAiOrder(PartyAiOrderType.EscortParty), _escortText, null, true, _escortHintText));
        list.Add(new InquiryElement(new PartyAiOrder(PartyAiOrderType.StayInSettlement), _stayInSettlementText, null, true, _stayInSettlementHintText));
        list.Add(new InquiryElement(new PartyAiOrder(PartyAiOrderType.VisitSettlement), _visitText, null, true, _visitHintText));
        if (!fallback && allowSieging)
        {
            list.Add(new InquiryElement(new PartyAiOrder(PartyAiOrderType.BesiegeSettlement), _besiegeText, null, true, _besiegeHintText));
        }
        list.Add(new InquiryElement(new PartyAiOrder(PartyAiOrderType.DefendSettlement), _defendText, null, true, _defendHintText));
        if (allowRecruitment)
        {
            list.Add(new InquiryElement(new PartyAiOrder(PartyAiOrderType.RecruitFromTemplate), _recruitText, null, true, _recruitHint));
        }
        if (fallback)
        {
            list.Add(new InquiryElement(new PartyAiOrder(PartyAiOrderType.None), new TextObject("{=koX9okuG}None").ToString(), null, true, string.Empty));
        }

        MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(_titleText, string.Empty, list, isExitShown: true, 1, 1, GameTexts.FindText("str_next").ToString(), GameTexts.FindText("str_cancel").ToString(), CreateCallback, null, "", true));
    }

    private void CreateCallback(List<InquiryElement> list)
    {
        if (list is null || list.Count == 0)
        {
            return;
        }

        if (list.FirstOrDefault()?.Identifier is not PartyAiOrder order)
        {
            return;
        }

        string title = new TextObject("{=PAIZScpdz8d}Select a target").ToString();
        List<InquiryElement> newList = new();

        switch (order.Behavior)
        {
            case PartyAiOrderType.None:
            case PartyAiOrderType.RecruitFromTemplate:
                ChooseTargetCallback(list);
                return;
            case PartyAiOrderType.EscortParty:
                Hero hero = _hero;

                var parties = new List<MobileParty?>();
                var factionComponents = hero.MapFaction?.WarPartyComponents.Select(p => p?.MobileParty);
                if (factionComponents is not null)
                {
                    parties.AddRange(factionComponents);
                }

                if (hero.Clan?.Kingdom is not null)
                {
                    var kingdomComponents = hero.Clan.Kingdom.WarPartyComponents.Select(p => p?.MobileParty);
                    parties.AddRange(kingdomComponents);
                }

                if (hero.PartyBelongedTo is MobileParty heroParty)
                {
                    var partiesInRange = MobileParty.All
                        .Where(m => m?.MapFaction != null
                            && m.GetPosition2D.Distance(heroParty.GetPosition2D) <= heroParty.SeeingRange * 2f
                            && !m.IsGarrison
                            && !m.IsMilitia
                            && !FactionManager.IsAtWarAgainstFaction(m.MapFaction, hero.MapFaction));
                    parties.AddRange(partiesInRange);
                }

                var ordered = parties
                    .OfType<MobileParty>()
                    .Where(p => p.Party != null && PartyAiEntitySettings.CanEscort(hero.IsPartyLeader ? hero.PartyBelongedTo : null, p))
                    .DistinctBy(p => p.Id)
                    .OrderByDescending(s => s.ActualClan?.Equals(hero.Clan))
                    .ThenBy(s => s.Name?.ToString())
                    .ToList();
                foreach (MobileParty mobileParty in ordered)
                {
                    PartyAiOrder insert = new(order.Behavior, mobileParty);
                    CharacterObject? character = ConversationHelper.GetConversationCharacterPartyLeader(mobileParty.Party);
                    if (character == null)
                    {
                        newList.Add(new InquiryElement(insert, mobileParty.Name?.ToString(), null));
                    }
                    else
                    {
                        newList.Add(new InquiryElement(insert, mobileParty.Name?.ToString(), new CharacterImageIdentifier(CharacterCode.CreateFrom(character))));
                    }
                }
                break;
            case PartyAiOrderType.VisitSettlement:
            case PartyAiOrderType.StayInSettlement:
            case PartyAiOrderType.DefendSettlement:
                if (_hero.MapFaction is IFaction friendlyFaction)
                {
                    List<Settlement> settlements = Settlement.All
                        .Where(s => s?.MapFaction != null && (s.IsFortification || (s.IsVillage && order.Behavior != PartyAiOrderType.DefendSettlement))
                            && (order.Behavior == PartyAiOrderType.DefendSettlement || !s.IsUnderSiege)
                            && !FactionManager.IsAtWarAgainstFaction(friendlyFaction, s.MapFaction))
                        .ToList();

                    foreach (Settlement settlement in settlements
                        .OrderByDescending(s => s.OwnerClan?.Equals(_hero?.Clan) == true)
                        .ThenByDescending(s => s.IsTown)
                        .ThenByDescending(s => s.IsCastle)
                        .ThenBy(s => s.Name?.ToString() ?? string.Empty))
                    {
                        PartyAiOrder insert = new(order.Behavior, settlement);
                        newList.Add(new InquiryElement(insert, settlement.Name?.ToString() ?? string.Empty, new BannerImageIdentifier(settlement.OwnerClan?.Banner, false)));
                    }
                }
                break;
            case PartyAiOrderType.PatrolAroundPoint:
                List<Settlement> patrolSettlements = Settlement.All
                    .Where(s => s?.MapFaction != null && (s.IsFortification || s.IsVillage)
                        && (_hero.MapFaction == null || !FactionManager.IsAtWarAgainstFaction(_hero.MapFaction, s.MapFaction)))
                    .ToList();
                if (_hero.Clan?.Settlements is { Count: > 0 })
                    newList.Add(new(new PartyAiOrder(PartyAiOrderType.PatrolClanLands), new TextObject("{=PAIb2F6Hyfs}Patrol Clan Territory").ToString(), new BannerImageIdentifier(_hero?.ClanBanner, false)));
                foreach (Settlement settlement in patrolSettlements
                    .OrderByDescending(s => s.OwnerClan?.Equals(_hero?.Clan) == true)
                    .ThenByDescending(s => s.IsTown)
                    .ThenByDescending(s => s.IsCastle)
                    .ThenBy(s => s.Name?.ToString() ?? string.Empty))
                {
                    PartyAiOrder insert = new(order.Behavior, settlement);
                    newList.Add(new InquiryElement(insert, settlement.Name?.ToString() ?? string.Empty, new BannerImageIdentifier(settlement.MapFaction?.Banner, false)));
                }
                break;
            case PartyAiOrderType.BesiegeSettlement:
                if (_hero.MapFaction is IFaction playerFaction)
                {
                    foreach (Settlement settlement in Settlement.All
                        .Where(s => s?.MapFaction != null && FactionManager.IsAtWarAgainstFaction(s.MapFaction, playerFaction) && s.IsFortification)
                        .OrderByDescending(s => s.IsTown)
                        .ThenBy(s => s.Name?.ToString() ?? string.Empty))
                    {
                        PartyAiOrder insert = new(order.Behavior, settlement);
                        newList.Add(new InquiryElement(insert, settlement.Name?.ToString() ?? string.Empty, new BannerImageIdentifier(settlement.MapFaction?.Banner, false)));
                    }
                }
                break;
            default:
                break;
        }

        if (newList.Count == 0)
        {
            TaleWorlds.Library.InformationManager.DisplayMessage(new(new TextObject("{=PAI_NO_TARGETS}No valid targets are available for this order.").ToString()));
            return;
        }

        MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(title, null, newList, isExitShown: true, 1, 1, GameTexts.FindText("str_ok").ToString(), GameTexts.FindText("str_cancel").ToString(), ChooseTargetCallback, null, null, true));
    }

    private void ChooseTargetCallback(List<InquiryElement> list)
    {
        if (list is null || list.Count == 0)
        {
            return;
        }

        if (list.FirstOrDefault()?.Identifier is not PartyAiOrder order)
        {
            return;
        }

        _onSelected(order);
    }
}
