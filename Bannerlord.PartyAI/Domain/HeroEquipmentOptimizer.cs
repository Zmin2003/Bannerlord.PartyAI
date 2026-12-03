using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.MountAndBlade;

namespace Bannerlord.PartyAI.Domain;

internal static class HeroEquipmentOptimizer
{
    private static readonly EquipmentIndex[] EquipmentSlots =
    [
        EquipmentIndex.Head,
        EquipmentIndex.Body,
        EquipmentIndex.Leg,
        EquipmentIndex.Gloves,
        EquipmentIndex.Cape,
        EquipmentIndex.Horse,
        EquipmentIndex.HorseHarness,
        EquipmentIndex.Weapon0,
        EquipmentIndex.Weapon1,
        EquipmentIndex.Weapon2,
        EquipmentIndex.Weapon3
    ];

    internal static HashSet<string>? GetLockedItemIds(MobileParty? party)
    {
        if (party != MobileParty.MainParty)
        {
            return null;
        }

        IEnumerable<string>? locks = Campaign.Current?
            .GetCampaignBehavior<IViewDataTracker>()?
            .GetInventoryLocks();
        if (locks is null)
        {
            return null;
        }

        return new HashSet<string>(locks, StringComparer.Ordinal);
    }

    internal static bool IsItemLocked(EquipmentElement element, HashSet<string>? lockedItemIds)
    {
        if (lockedItemIds is null || lockedItemIds.Count == 0 || element.Item is null)
        {
            return false;
        }

        string key = element.Item.StringId ?? string.Empty;
        if (element.ItemModifier is not null && !string.IsNullOrEmpty(element.ItemModifier.StringId))
        {
            key += element.ItemModifier.StringId;
        }

        return lockedItemIds.Contains(key);
    }

    internal static int OptimizeParty(MobileParty party)
    {
        if (party?.ItemRoster is null || party.MemberRoster is null)
        {
            return 0;
        }

        HashSet<string>? lockedItemIds = GetLockedItemIds(party);

        List<Hero> heroes = new[] { party.LeaderHero }
            .Concat(party.MemberRoster
                .GetTroopRoster()
                .Where(element => element.Character is not null && element.Character.IsHero)
                .Select(element => element.Character.HeroObject))
            .Where(hero => hero is not null
                && hero != Hero.MainHero
                && hero.BattleEquipment is not null
                && hero.CanHeroEquipmentBeChanged())
            .Select(hero => hero!)
            .Distinct()
            .OrderByDescending(hero => hero.Level)
            .ToList();

        int changed = 0;
        foreach (Hero hero in heroes)
        {
            foreach (EquipmentIndex slot in EquipmentSlots)
            {
                if (TryUpgradeSlot(party, hero, slot, lockedItemIds))
                {
                    changed++;
                }
            }
        }

        return changed;
    }

    private static bool TryUpgradeSlot(
        MobileParty party,
        Hero hero,
        EquipmentIndex slot,
        HashSet<string>? lockedItemIds)
    {
        Equipment? equipment = hero.BattleEquipment;
        if (equipment is null)
        {
            return false;
        }

        EquipmentElement current = equipment[slot];
        if (!current.IsEmpty
            && (current.IsQuestItem || current.Item is null || !current.Item.IsTransferable))
        {
            return false;
        }

        // Preserve foot vs mounted role: do not mount a foot companion automatically.
        if (slot == EquipmentIndex.Horse && current.IsEmpty)
        {
            return false;
        }

        // A horse harness requires an equipped mount with a valid Monster.
        EquipmentElement currentHorse = equipment[EquipmentIndex.Horse];
        bool isMounted = !currentHorse.IsEmpty && currentHorse.Item is not null;
        if (slot == EquipmentIndex.HorseHarness
            && (!isMounted || currentHorse.Item?.HorseComponent?.Monster is null))
        {
            return false;
        }

        // Keep each hero's weapon role intact; empty weapon slots are not filled blindly.
        bool isWeaponSlot = slot >= EquipmentIndex.Weapon0 && slot <= EquipmentIndex.Weapon3;
        if (isWeaponSlot && (current.IsEmpty || current.Item is null))
        {
            return false;
        }

        ItemRosterElement? best = party.ItemRoster
            .Where(element => element.Amount > 0
                && !element.EquipmentElement.IsEmpty
                && !element.EquipmentElement.IsQuestItem
                && element.EquipmentElement.Item is not null
                && element.EquipmentElement.Item.IsTransferable
                && !IsItemLocked(element.EquipmentElement, lockedItemIds)
                && Equipment.IsItemFitsToSlot(slot, element.EquipmentElement.Item)
                && CanUse(hero, element.EquipmentElement.Item)
                && IsCompatibleWithRoleAndEquipment(slot, element.EquipmentElement.Item, current, equipment, isMounted))
            .OrderByDescending(element => Score(element.EquipmentElement, slot))
            .Select(element => (ItemRosterElement?)element)
            .FirstOrDefault();

        if (!best.HasValue
            || Score(best.Value.EquipmentElement, slot) <= Score(current, slot))
        {
            return false;
        }

        if (!current.IsEmpty)
        {
            party.ItemRoster.AddToCounts(current, 1);
        }

        party.ItemRoster.AddToCounts(best.Value.EquipmentElement, -1);
        equipment[slot] = best.Value.EquipmentElement;
        return true;
    }

    private static bool IsCompatibleWithRoleAndEquipment(
        EquipmentIndex slot,
        ItemObject candidate,
        EquipmentElement current,
        Equipment equipment,
        bool isMounted)
    {
        if (slot == EquipmentIndex.Horse)
        {
            if (candidate.HorseComponent?.IsMount != true)
            {
                return false;
            }

            EquipmentElement harness = equipment[EquipmentIndex.HorseHarness];
            if (!harness.IsEmpty && harness.Item?.ArmorComponent is not null)
            {
                int? mountFamily = candidate.HorseComponent.Monster?.FamilyType;
                if (!mountFamily.HasValue || mountFamily.Value != harness.Item.ArmorComponent.FamilyType)
                {
                    return false;
                }
            }

            return true;
        }

        if (slot == EquipmentIndex.HorseHarness)
        {
            Monster? mountMonster = equipment[EquipmentIndex.Horse].Item?.HorseComponent?.Monster;
            ArmorComponent? harnessArmor = candidate.ArmorComponent;
            return mountMonster is not null
                && harnessArmor is not null
                && mountMonster.FamilyType == harnessArmor.FamilyType;
        }

        if (slot >= EquipmentIndex.Weapon0 && slot <= EquipmentIndex.Weapon3)
        {
            if (current.Item is null || candidate.ItemType != current.Item.ItemType)
            {
                return false;
            }

            WeaponComponentData? currentPrimary = current.Item.PrimaryWeapon;
            if (currentPrimary is not null)
            {
                WeaponComponentData? candidatePrimary = candidate.PrimaryWeapon;
                if (candidatePrimary is null || candidatePrimary.WeaponClass != currentPrimary.WeaponClass)
                {
                    return false;
                }
            }

            if (isMounted && !IsUsableOnHorseback(candidate))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsUsableOnHorseback(ItemObject item)
    {
        WeaponComponentData? primary = item.PrimaryWeapon;
        if (primary is null)
        {
            return true;
        }

        if ((primary.WeaponFlags & WeaponFlags.CantReloadOnHorseback) != 0)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(primary.ItemUsage))
        {
            try
            {
                ItemObject.ItemUsageSetFlags usageFlags = MBItem.GetItemUsageSetFlags(primary.ItemUsage);
                if ((usageFlags & ItemObject.ItemUsageSetFlags.RequiresNoMount) != 0)
                {
                    return false;
                }
            }
            catch
            {
                if (primary.ItemUsage.IndexOf("long_bow", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return false;
                }
            }
        }

        return true;
    }

    private static bool CanUse(Hero hero, ItemObject item)
    {
        return item.RelevantSkill is null
            || item.Difficulty <= 0
            || hero.GetSkillValue(item.RelevantSkill) >= item.Difficulty;
    }

    private static float Score(EquipmentElement element, EquipmentIndex slot)
    {
        if (element.IsEmpty || element.Item is null)
        {
            return 0f;
        }

        ItemObject item = element.Item;

        if (slot == EquipmentIndex.Horse)
        {
            EquipmentElement noHarness = EquipmentElement.Invalid;
            int speed = element.GetModifiedMountSpeed(in noHarness);
            int maneuver = element.GetModifiedMountManeuver(in noHarness);
            int hitPoints = element.GetModifiedMountHitPoints();
            int charge = element.GetModifiedMountCharge(in noHarness);

            return (speed * 3f + maneuver * 2f + hitPoints * 0.6f + charge * 1.5f) * 1000f
                + item.Tierf * 10000f
                + item.Effectiveness * 100f
                + element.ItemValue;
        }

        if (slot >= EquipmentIndex.Weapon0 && slot <= EquipmentIndex.Weapon3)
        {
            WeaponComponentData? primary = item.PrimaryWeapon;
            if (primary is null)
            {
                return item.Tierf * 10000f + item.Effectiveness * 100f + element.ItemValue;
            }

            if (primary.IsShield)
            {
                return element.GetModifiedMaximumHitPointsForUsage(0) * 50f
                    + primary.BodyArmor * 400f
                    + primary.WeaponLength * 5f
                    + item.Tierf * 10000f
                    + element.ItemValue;
            }

            if (primary.IsAmmo)
            {
                return element.GetModifiedMissileDamageForUsage(0) * 1000f
                    + element.GetModifiedStackCountForUsage(0) * 150f
                    + item.Tierf * 10000f
                    + element.ItemValue;
            }

            if (primary.IsRangedWeapon || primary.IsBow || primary.IsCrossBow || primary.IsConsumable)
            {
                return element.GetModifiedMissileDamageForUsage(0) * 100f
                    + element.GetModifiedMissileSpeedForUsage(0) * 40f
                    + primary.Accuracy * 25f
                    + element.GetModifiedStackCountForUsage(0) * 60f
                    + item.Tierf * 10000f
                    + element.ItemValue;
            }

            int bestDamage = Math.Max(
                element.GetModifiedSwingDamageForUsage(0),
                element.GetModifiedThrustDamageForUsage(0));
            int bestSpeed = Math.Max(
                element.GetModifiedSwingSpeedForUsage(0),
                element.GetModifiedThrustSpeedForUsage(0));
            return bestDamage * 100f
                + bestSpeed * 40f
                + element.GetModifiedHandlingForUsage(0) * 20f
                + primary.WeaponLength * 5f
                + item.Tierf * 10000f
                + element.ItemValue;
        }

        float protection = slot switch
        {
            EquipmentIndex.Head => element.GetModifiedHeadArmor(),
            EquipmentIndex.Body => element.GetModifiedBodyArmor() + element.GetModifiedArmArmor() * 0.7f + element.GetModifiedLegArmor() * 0.5f,
            EquipmentIndex.Leg => element.GetModifiedLegArmor(),
            EquipmentIndex.Gloves => element.GetModifiedArmArmor(),
            EquipmentIndex.Cape => element.GetModifiedBodyArmor() + element.GetModifiedArmArmor(),
            EquipmentIndex.HorseHarness => element.GetModifiedMountBodyArmor(),
            _ => 0f
        };

        return protection * 100000f
            + item.Tierf * 10000f
            + item.Effectiveness * 100f
            + element.ItemValue;
    }
}
