using TaleWorlds.Core;

namespace TaleWorlds.CampaignSystem
{
    public interface IViewDataTracker { IEnumerable<string>? GetInventoryLocks(); }
    public class Campaign : IViewDataTracker
    {
        public static Campaign? Current { get; set; }
        public string[]? Locks { get; set; }
        public IEnumerable<string>? GetInventoryLocks() => Locks;
        public T? GetCampaignBehavior<T>() where T : class => this as T;
    }
    public partial class Hero
    {
        public Clan Clan { get; set; } = new();
        public Clan? CompanionOf { get; init; }
        public Equipment BattleEquipment { get; } = new();
        public int Level { get; init; }
        public bool IsChild { get; init; }
        public bool IsPrisoner { get; init; }
        public bool IsActive { get; init; } = true;
        public bool IsAlive { get; init; } = true;
        public bool CanHeroEquipmentBeChanged() => true;
        public int GetSkillValue(object skill) => 0;
    }
}

namespace TaleWorlds.CampaignSystem.Party
{
    public partial class MobileParty
    {
        public Members MemberRoster { get; } = new();
        public Inventory ItemRoster { get; } = new();
    }
    public class Members : List<Member>
    {
        public IEnumerable<Member> GetTroopRoster() => this;
    }
    public record Member(Hero HeroObject)
    {
        public Member Character => this;
        public int Number => 1;
        public bool IsHero => true;
    }
    public class Inventory : List<ItemRosterElement>
    {
        public int FindIndexOfElement(EquipmentElement e) => FindIndex(x => x.EquipmentElement == e);
        public int GetElementNumber(int i) => this[i].Amount;
        public void AddToCounts(EquipmentElement e, int delta)
        {
            int index = FindIndexOfElement(e);
            int count = (index >= 0 ? this[index].Amount : 0) + delta;
            if (count < 0) throw new InvalidOperationException("Missing inventory item");
            if (index >= 0) RemoveAt(index);
            if (count > 0) Add(new(e, count));
        }
    }
}

namespace TaleWorlds.Core
{
    public enum EquipmentIndex { Weapon0, Weapon1, Weapon2, Weapon3, Head, Body, Leg, Gloves, Cape, Horse, HorseHarness }
    public record ItemRosterElement(EquipmentElement EquipmentElement, int Amount);
    public record ItemModifier(string StringId, int Bonus);
    public record Monster(int FamilyType);
    public record HorseComponent(Monster? Monster, bool IsMount = true);
    public record ArmorComponent(int FamilyType);
    public record ItemObject(string StringId, EquipmentIndex Slot, int Stat, int Value = 0)
    {
        public bool IsTransferable { get; init; } = true;
        public HorseComponent? HorseComponent { get; init; }
        public ArmorComponent? ArmorComponent { get; init; }
        public object? RelevantSkill { get; init; }
        public int Difficulty { get; init; }
        public int ItemType => (int)Slot;
        public float Effectiveness => Stat;
        public WeaponComponentData? PrimaryWeapon => null;
        public enum ItemUsageSetFlags { RequiresNoMount = 1 }
    }
    public enum WeaponFlags { CantReloadOnHorseback = 1 }
    public record WeaponComponentData(int WeaponClass, WeaponFlags WeaponFlags, string ItemUsage,
        bool IsShield, int BodyArmor, int WeaponLength, bool IsAmmo, bool IsRangedWeapon, bool IsBow,
        bool IsCrossBow, bool IsConsumable, int Accuracy);
    public class Equipment
    {
        private readonly Dictionary<EquipmentIndex, EquipmentElement> _slots = new();
        public EquipmentElement this[EquipmentIndex index]
        {
            get => _slots.GetValueOrDefault(index);
            set => _slots[index] = value;
        }
        public static bool IsItemFitsToSlot(EquipmentIndex slot, ItemObject item) => item.Slot == slot;
    }
    public readonly record struct EquipmentElement(ItemObject Item, ItemModifier? ItemModifier = null, bool IsQuestItem = false)
    {
        public static EquipmentElement Invalid => default;
        public bool IsEmpty => Item is null;
        public int ItemValue => Item.Value;
        private int Stat => Item.Stat + (ItemModifier?.Bonus ?? 0);
        public int GetModifiedHeadArmor() => Stat;
        public int GetModifiedArmArmor() => Stat;
        public int GetModifiedBodyArmor() => Stat;
        public int GetModifiedLegArmor() => Stat;
        public int GetModifiedMountBodyArmor() => Stat;
        public int GetModifiedMountHitPoints() => Stat;
        public int GetModifiedMountSpeed(in EquipmentElement harness) => Stat;
        public int GetModifiedMountManeuver(in EquipmentElement harness) => Stat;
        public int GetModifiedMountCharge(in EquipmentElement harness) => Stat;
        public int GetModifiedMaximumHitPointsForUsage(int i) => Stat;
        public int GetModifiedMissileDamageForUsage(int i) => Stat;
        public int GetModifiedStackCountForUsage(int i) => Stat;
        public int GetModifiedMissileSpeedForUsage(int i) => Stat;
        public int GetModifiedSwingDamageForUsage(int i) => Stat;
        public int GetModifiedThrustDamageForUsage(int i) => Stat;
        public int GetModifiedSwingSpeedForUsage(int i) => Stat;
        public int GetModifiedThrustSpeedForUsage(int i) => Stat;
        public int GetModifiedHandlingForUsage(int i) => Stat;
    }
}

namespace TaleWorlds.MountAndBlade
{
    public static class MBItem
    {
        public static ItemObject.ItemUsageSetFlags GetItemUsageSetFlags(string usage) => 0;
    }
}
