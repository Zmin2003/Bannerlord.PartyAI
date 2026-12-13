using Bannerlord.PartyAI.Models;
using System;
using System.Linq;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace Bannerlord.PartyAI.Domain;

public static class PartyHorseTrading
{
    private const int SaleThreshold = 10;

    public static bool TryBuyAndSellHorses(MobileParty mobileParty, Settlement settlement)
    {
        if (SubModule.PartySettingsManager is null
            || mobileParty?.Party is null
            || mobileParty.LeaderHero is null
            || settlement?.Party is null)
        {
            return false;
        }

        PartyAiEntitySettings settings = SubModule.PartySettingsManager.Settings(mobileParty.LeaderHero);
        if (!CanTradeHorses(mobileParty, settlement, settings))
        {
            return false;
        }

        int mountOverhead = mobileParty.Party.NumberOfMounts - mobileParty.Party.NumberOfMenWithoutHorse;
        if (mountOverhead > SaleThreshold)
        {
            SellHorses(mobileParty, settlement, mountOverhead);
        }
        else if (mountOverhead < 0)
        {
            BuyHorses(mobileParty, settlement, settings);
        }

        return true;
    }

    private static void SellHorses(MobileParty mobileParty, Settlement settlement, int totalAmountToSell)
    {
        if (mobileParty.ItemRoster is null || mobileParty.Party is null || settlement.Party is null)
        {
            return;
        }

        var horses = mobileParty.ItemRoster
            .Where(element => !element.EquipmentElement.IsEmpty && element.Amount > 0 && element.EquipmentElement.Item?.IsMountable == true)
            .OrderByDescending(element => GetBuyPrice(element, mobileParty, settlement))
            .ToList();

        var amountToSell = totalAmountToSell;
        foreach (var horse in horses)
        {
            int count = Math.Min(amountToSell, horse.Amount);
            if (count <= 0)
            {
                continue;
            }

            SellItemsAction.Apply(mobileParty.Party, settlement.Party, horse, count, settlement);
            amountToSell -= count;

            if (amountToSell <= 0)
            {
                break;
            }
        }
    }

    private static void BuyHorses(MobileParty mobileParty, Settlement settlement, PartyAiEntitySettings settings)
    {
        if (mobileParty.Party is null || mobileParty.LeaderHero is null || settlement.Party?.ItemRoster is null)
        {
            return;
        }

        var horses = settlement.Party.ItemRoster
            .Where(element => element.Amount > 0 && IsHorseToBuy(element))
            .OrderBy(element => GetBuyPrice(element, mobileParty, settlement))
            .ToList();

        var totalCosts = 0;
        var oldGold = mobileParty.LeaderHero.Gold;
        var budget = Math.Min(settings.BuyHorsesBudgetToday, oldGold);
        if (budget <= 0) return;

        foreach (var element in horses)
        {
            var price = GetBuyPrice(element, mobileParty, settlement);
            if (price <= 0)
            {
                continue;
            }

            int amount = element.Amount;
            var projectedPrice = amount * price * 1.05f;
            if (projectedPrice > budget)
            {
                amount = MathF.Floor((float)budget / price);
            }

            int mountDeficit = mobileParty.Party.NumberOfMenWithoutHorse
                - mobileParty.Party.NumberOfMounts;

            amount = Math.Min(amount, mountDeficit);

            if (amount <= 0)
            {
                break;
            }

            SellItemsAction.Apply(settlement.Party, mobileParty.Party, element, amount, settlement);

            var newGold = mobileParty.LeaderHero.Gold;
            var actualPrice = oldGold - newGold;
            oldGold = newGold;

            totalCosts += actualPrice;
            budget -= actualPrice;
        }

        settings.DeductHorseBudget(totalCosts);
    }

    private static bool CanTradeHorses(
        MobileParty mobileParty,
        Settlement settlement,
        PartyAiEntitySettings settings)
    {
        return mobileParty != MobileParty.MainParty
            && !mobileParty.IsDisbanding
            && (settlement.IsTown || settlement.IsVillage)
            && SubModule.PartySettingsManager.IsHeroManageable(mobileParty.LeaderHero)
            && settings.BuyHorses;
    }

    private static bool IsHorseToBuy(ItemRosterElement element)
    {
        var equipment = element.EquipmentElement;

        return equipment.Item?.HasHorseComponent == true
            && equipment.Item.HorseComponent?.IsMount == true
            && equipment.ItemModifier is null;
    }

    private static int GetBuyPrice(ItemRosterElement element, MobileParty mobileParty, Settlement settlement)
    {
        var equipment = element.EquipmentElement;

        var itemPrice = settlement.IsTown
            ? settlement.Town?.GetItemPrice(equipment, mobileParty) ?? 0
            : settlement.Village?.GetItemPrice(equipment, mobileParty) ?? 0;

        return itemPrice;
    }
}
