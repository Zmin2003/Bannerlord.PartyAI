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

    internal static bool TryGetLockedItemIds(MobileParty? party, out HashSet<string>? lockedItemIds)
    {
        lockedItemIds = null;
        if (party is null)
            return false;
        if (party != MobileParty.MainParty)
            return true;

        IEnumerable<string>? locks = Campaign.Current?
            .GetCampaignBehavior<IViewDataTracker>()?
            .GetInventoryLocks();
        if (locks is null)
            return false;

        lockedItemIds = new HashSet<string>(locks, StringComparer.Ordinal);
        return true;
    }

    internal static bool IsProtected(EquipmentElement element, HashSet<string>? lockedItemIds)
    {
        if (element.IsEmpty || element.IsQuestItem || element.Item?.IsTransferable != true)
            return true;
        if (lockedItemIds is null)
            return false;

        string id = element.Item.StringId;
        if (string.IsNullOrEmpty(id) || lockedItemIds.Contains(id))
            return true;

        string? modifier = element.ItemModifier?.StringId;
        return !string.IsNullOrEmpty(modifier) && lockedItemIds.Contains(id + modifier);
    }

    internal static int OptimizeParty(MobileParty party, HashSet<string>? lockedItemIds)
    {
        if (party?.ItemRoster is null || party.MemberRoster is null
            || (party.LeaderHero?.CompanionOf ?? party.LeaderHero?.Clan) is not Clan clan
            || (party == MobileParty.MainParty && lockedItemIds is null))
        {
            return 0;
        }

        List<Hero> heroes = party.MemberRoster.GetTroopRoster()
            .Where(element => element.Number > 0 && element.Character?.IsHero == true)
            .Select(element => element.Character.HeroObject)
            .OfType<Hero>()
            .Where(hero => hero != Hero.MainHero && hero.PartyBelongedTo == party
                && (hero.Clan == clan || hero.CompanionOf == clan)
                && hero.IsAlive && hero.IsActive && !hero.IsChild && !hero.IsPrisoner
                && hero.BattleEquipment is not null && hero.CanHeroEquipmentBeChanged())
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
        if (!current.IsEmpty && IsProtected(current, lockedItemIds))
        {
            return false;
        }

        // Preserve foot vs mounted role: do not mount a foot companion automatically.
        if (slot == EquipmentIndex.Horse)
        {
            EquipmentElement harness = equipment[EquipmentIndex.HorseHarness];
            if (current.IsEmpty || current.Item?.HorseComponent?.Monster == null
                || (!harness.IsEmpty && harness.Item?.ArmorComponent is null))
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

        // Rank on modified stats. A price or tier change alone is not an upgrade.
        EquipmentElement best = EquipmentElement.Invalid;
        float bestScore = Score(current, slot, equipment);
        foreach (ItemRosterElement element in party.ItemRoster)
        {
            EquipmentElement candidate = element.EquipmentElement;
            if (element.Amount <= 0 || candidate.Item is null
                || !Equipment.IsItemFitsToSlot(slot, candidate.Item)
                || IsProtected(candidate, lockedItemIds) || !CanUse(hero, candidate.Item)
                || !IsCompatibleWithRoleAndEquipment(slot, candidate.Item, current, equipment, isMounted))
                continue;

            float score = Score(candidate, slot, equipment);
            if (score > bestScore && !float.IsInfinity(score))
            {
                best = candidate;
                bestScore = score;
            }
        }

        if (best.IsEmpty)
            return false;

        // Reserve the exact stack (including its modifier) before returning the old item.
        int index = party.ItemRoster.FindIndexOfElement(best);
        if (index < 0 || party.ItemRoster.GetElementNumber(index) <= 0)
            return false;

        party.ItemRoster.AddToCounts(best, -1);
        try
        {
            equipment[slot] = best;
        }
        catch
        {
            party.ItemRoster.AddToCounts(best, 1);
            throw;
        }
        if (!current.IsEmpty)
            party.ItemRoster.AddToCounts(current, 1);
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
            if (candidate.HorseComponent?.IsMount != true || candidate.HorseComponent.Monster is null)
            {
                return false;
            }

            EquipmentElement harness = equipment[EquipmentIndex.HorseHarness];
            return harness.IsEmpty
                || candidate.HorseComponent.Monster.FamilyType == harness.Item?.ArmorComponent?.FamilyType;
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

    private static float Score(EquipmentElement element, EquipmentIndex slot, Equipment equipment)
    {
        if (element.IsEmpty || element.Item is null)
        {
            return 0f;
        }

        ItemObject item = element.Item;

        if (slot == EquipmentIndex.Horse)
        {
            EquipmentElement harness = equipment[EquipmentIndex.HorseHarness];
            int speed = element.GetModifiedMountSpeed(in harness);
            int maneuver = element.GetModifiedMountManeuver(in harness);
            int hitPoints = element.GetModifiedMountHitPoints();
            int charge = element.GetModifiedMountCharge(in harness);

            return speed * 3f + maneuver * 2f + hitPoints * 0.6f + charge * 1.5f;
        }

        if (slot >= EquipmentIndex.Weapon0 && slot <= EquipmentIndex.Weapon3)
        {
            WeaponComponentData? primary = item.PrimaryWeapon;
            if (primary is null)
            {
                return item.Effectiveness;
            }

            if (primary.IsShield)
            {
                return element.GetModifiedMaximumHitPointsForUsage(0) * 50f
                    + primary.BodyArmor * 400f
                    + primary.WeaponLength * 5f;
            }

            if (primary.IsAmmo)
            {
                return element.GetModifiedMissileDamageForUsage(0) * 1000f
                    + element.GetModifiedStackCountForUsage(0) * 150f;
            }

            if (primary.IsRangedWeapon || primary.IsBow || primary.IsCrossBow || primary.IsConsumable)
            {
                return element.GetModifiedMissileDamageForUsage(0) * 100f
                    + element.GetModifiedMissileSpeedForUsage(0) * 40f
                    + primary.Accuracy * 25f
                    + element.GetModifiedStackCountForUsage(0) * 60f;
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
                + primary.WeaponLength * 5f;
        }

        return slot switch
        {
            EquipmentIndex.Head => element.GetModifiedHeadArmor(),
            EquipmentIndex.Body => element.GetModifiedBodyArmor() + element.GetModifiedArmArmor() * 0.7f + element.GetModifiedLegArmor() * 0.5f,
            EquipmentIndex.Leg => element.GetModifiedLegArmor(),
            EquipmentIndex.Gloves => element.GetModifiedArmArmor(),
            EquipmentIndex.Cape => element.GetModifiedBodyArmor() + element.GetModifiedArmArmor(),
            EquipmentIndex.HorseHarness => element.GetModifiedMountBodyArmor(),
            _ => 0f
        };
    }
}
