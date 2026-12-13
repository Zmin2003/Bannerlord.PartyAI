// Minimal data and inquiry surfaces for running the real settings, order,
// composition and clipboard code without loading Bannerlord's native engine.
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Map;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace TaleWorlds.SaveSystem
{
    public class SaveablePropertyAttribute(int id) : Attribute { public int Id => id; }
}

namespace TaleWorlds.CampaignSystem.Map { public interface IMapPoint; }

namespace TaleWorlds.CampaignSystem
{
    public readonly record struct CampaignTime(float Hours)
    {
        public static CampaignTime Now { get; set; }
        public float ElapsedHoursUntilNow => Now.Hours - Hours;
    }

    public partial class Hero
    {
        public static Hero MainHero { get; } = new();
        public MobileParty? PartyBelongedTo { get; set; }
    }

    public class Clan { public List<Settlement> Settlements { get; } = []; }
    public class Army { public MobileParty? LeaderParty { get; set; } }
    public static class FactionManager
    {
        public static bool IsAtWarAgainstFaction(object a, object b) => a != b;
    }
}

namespace TaleWorlds.CampaignSystem.Party
{
    public partial class MobileParty : IMapPoint
    {
        public static MobileParty MainParty { get; } = new() { LeaderHero = Hero.MainHero };
        public Hero? LeaderHero { get; init; }
        public bool IsActive { get; set; } = true;
        public bool IsGarrison { get; set; }
        public bool IsMilitia { get; set; }
        public object? MapEvent { get; set; }
        public object? MapFaction { get; set; }
        public object Party { get; } = new();
        public Army? Army { get; set; }
        public Clan ActualClan { get; } = new();
        public Settlement? CurrentSettlement { get; set; }
        public float PartySizeRatio { get; set; }
        public int FoodDays { get; set; } = 4;
        public int GetNumDaysForFoodToLast() => FoodDays;
        public PartyAi Ai { get; } = new();
    }
    public class PartyAi
    {
        public bool RethinkAtNextHourlyTick { get; set; }
        public void SetDoNotMakeNewDecisions(bool _) { }
    }
}

namespace TaleWorlds.CampaignSystem.Settlements
{
    public class Settlement : IMapPoint
    {
        public bool IsUnderSiege { get; set; }
        public object? MapFaction { get; set; }
        public object Culture { get; } = new();
    }
}

namespace TaleWorlds.Localization
{
    public class TextObject(string text)
    {
        public TextObject SetTextVariable(string id, object value)
        {
            text = text.Replace("{" + id + "}", value.ToString());
            return this;
        }
        public override string ToString() => text;
    }
}

namespace TaleWorlds.Core
{
    public enum FormationClass { Infantry, Ranged, Cavalry, HorseArcher }
    public static class FormationExtensions { public static FormationClass FallbackClass(this FormationClass f) => f; }
    public static class GameTexts { public static TextObject FindText(string id) => new(id); }
    public class InquiryElement(object identifier, string text, object? _, bool enabled, string hint)
    {
        public object Identifier => identifier;
        public string Text => text;
        public bool Enabled => enabled;
        public string Hint => hint;
        public object? Image => _;
    }
    public record MultiSelectionInquiryData(string Title, string Description, List<InquiryElement> Choices,
        bool Exit, int Min, int Max, string Ok, string Cancel, Action<List<InquiryElement>> Confirm, Action? Back);
    public static class MBInformationManager
    {
        public static MultiSelectionInquiryData? Current { get; private set; }
        public static void ShowMultiSelectionInquiry(MultiSelectionInquiryData data) => Current = data;
    }
}

namespace Bannerlord.PartyAI
{
    public class PAICustomTemplate
    {
        public Domain.Models.PartyComposition? RecommendedComposition { get; set; }
        public List<object> TroopCultures { get; } = [];
        public Roster? UpgradeTargets { get; set; }
    }
    public class Roster(params FormationClass[] classes)
    {
        public IEnumerable<Troop> GetTroopRoster() => classes.Select(f => new Troop(f));
    }
    public record Troop(FormationClass DefaultFormationClass) { public Troop Character => this; }
    public static class SubModule { public static SettingsManager PartySettingsManager { get; } = new(); }
    public class SettingsManager { public int TroopsConvertedPerDay => 4; }
}
