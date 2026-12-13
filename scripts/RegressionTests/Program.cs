using Bannerlord.PartyAI;
using Bannerlord.PartyAI.Domain;
using Bannerlord.PartyAI.Domain.Models;
using Bannerlord.PartyAI.Models;
using Bannerlord.PartyAI.ViewModels.Dialogs;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using static Bannerlord.PartyAI.Domain.Models.PartyAiOrderType;

static void Check(bool condition, string name)
{
    if (!condition) throw new InvalidOperationException(name);
}

static PartyAiEntitySettings NewParty(out MobileParty party)
{
    var hero = new Hero();
    party = new MobileParty { LeaderHero = hero };
    hero.PartyBelongedTo = party;
    return new PartyAiEntitySettings(hero);
}

static CopyPaste Copy(PartyAiEntitySettings source, params string[] ids)
{
    CopyPaste? result = null;
    CopyPaste.Choose(source, true, selected => result = selected);
    var inquiry = MBInformationManager.Current!;
    var choices = ids.Select(id => inquiry.Choices.Single(c => c.Text.StartsWith("{=" + id + "}"))).ToList();
    inquiry.Confirm(choices);
    return result ?? throw new InvalidOperationException("No clipboard");
}

var source = NewParty(out var party);
var town = new Settlement();
var other = new Settlement();
source.SetFallbackOrder(new(StayInSettlement, town));
Check(source.Order?.IsFallback == true && source.Order != source.FallbackOrder, "fallback starts as separate instance");
source.Enqueue(new(VisitSettlement, other));
source.Enqueue(new(DefendSettlement, town));
Check(source.Order?.Target == other && source.OrderQueue.Count == 1, "manual order preempts fallback");
source.SetFallbackOrder(new(StayInSettlement, other));
Check(source.Order?.Behavior == VisitSettlement, "editing fallback preserves manual order");
source.ClearOrder();
Check(source.Order?.Behavior == DefendSettlement, "FIFO promotion");
source.ClearOrder();
source.TryStartFallback();
Check(source.Order?.IsFallback == true && source.Order.Target == other, "fallback resumes");
source.ClearOrder(targetUnavailable: true);
source.TryStartFallback();
Check(!source.HasActiveOrder && source.FallbackRetryPending, "unreachable fallback avoids hourly spam");
CampaignTime.Now = new(6);
source.TryStartFallback();
Check(source.Order?.IsFallback == true, "failed fallback retries after six campaign hours");
source.SetFallbackOrder(new(None));
Check(!source.HasActiveOrder && source.FallbackOrder == null, "none clears running fallback");
source.OrderQueue = [null!, new(None), new(AttackParty), new((PartyAiOrderType)99), new(VisitSettlement, town)];
source.ScrubLegacyOrders();
Check(source.Order?.Target == town && source.OrderQueue.Count == 0, "orphan queue restored, retired orders removed");
source.ClearAllOrders();
party.FoodDays = 3;
source.SetFallbackOrder(new(VisitSettlement, town));
Check(!source.HasActiveOrder, "food has priority");
party.FoodDays = 4;
party.CurrentSettlement = town;
source.TryStartFallback();
Check(!source.HasActiveOrder, "completed visit stays idle");
party.CurrentSettlement = null;
party.MapEvent = new();
source.TryStartFallback();
Check(!source.HasActiveOrder, "map event has priority");
party.MapEvent = null;
party.MapFaction = new();
town.MapFaction = new();
source.TryStartFallback();
Check(!source.HasActiveOrder, "hostile destination rejected");
town.MapFaction = party.MapFaction;
source.SetFallbackOrder(new(EscortParty, party));
Check(!source.HasActiveOrder, "cannot escort self");
source.AllowRecruitment = false;
source.SetFallbackOrder(new(RecruitFromTemplate));
Check(!source.HasActiveOrder, "recruitment disabled");
source.AllowRecruitment = true;
party.PartySizeRatio = 1f;
source.TryStartFallback();
Check(!source.HasActiveOrder, "full party stays idle");

var passenger = new PartyAiEntitySettings(new Hero { PartyBelongedTo = MobileParty.MainParty });
MobileParty.MainParty.Army = new Army();
passenger.SetOrder(VisitSettlement, town);
Check(MobileParty.MainParty.Army != null && !MobileParty.MainParty.Ai.RethinkAtNextHourlyTick, "passenger cannot change host party");

var target = NewParty(out var destination);
target.SetOrder(DefendSettlement, other);
target.Enqueue(new(VisitSettlement, other));
target.SetFallbackOrder(new(StayInSettlement, town));
target.DeductTroopsConvertibleToday(2);
target.DeductHorseBudget(125);
int remaining = target.TroopsConvertibleToday;
source.SetOrder(VisitSettlement, town);
source.Enqueue(new(DefendSettlement, town));
source.MaxTroopTier = 3;
source.Composition = new(.5f, .1f, .3f, .1f);
source.FilteredSettlements.Add(town);
var options = Copy(source, "PAIQnwbXcqc");
source.MaxTroopTier = 4;
source.FilteredSettlements.Clear();
options.Apply(target, true);
Check(target.MaxTroopTier == 3 && target.FilteredSettlements.Single() == town, "snapshot is independent");
Check(target.Order?.Behavior == DefendSettlement && target.OrderQueue.Single().Target == other
    && target.FallbackOrder?.Target == town && target.Composition.Infantry == .35f, "options preserve unrelated settings");
Check(target.TroopsConvertibleToday == remaining && target.BuyHorsesBudgetToday == 375, "paste cannot replenish daily budgets");
target.SetHorseBudget(0);
target.SetHorseBudget(500);
Check(target.BuyHorsesBudgetToday == 375, "lowering and raising a budget cannot undo spending");
var orders = Copy(source, "PAI_ORDER_QUEUE");
source.OrderQueue.Clear();
orders.Apply(target, true);
Check(target.Order?.Behavior == VisitSettlement && target.OrderQueue.Single().Target == town, "order snapshot");
target.OrderQueue.Clear();
orders.Apply(target, true);
Check(target.OrderQueue.Count == 1, "pasted queues are independent");
Check(!orders.CanPasteTo(target, false), "player cannot receive AI commands");
source.SetOrder(EscortParty, destination);
Check(!Copy(source, "PAI_ORDER_QUEUE").CanPasteTo(target, true), "reject self escort on paste");
source.SetFallbackOrder(null);
Copy(source, "PAI_COPY_FALLBACK").Apply(target, true);
Check(target.FallbackOrder == null && target.OrderQueue.Count == 1, "empty fallback clears only fallback");
source.PartyTemplate = new PAICustomTemplate { RecommendedComposition = new(1, 0, 0, 0) };
Copy(source, "PAI42PrfM04", "PAIrkbpwijb").Apply(target, true);
Check(target.Composition.Infantry == .5f && target.PartyTemplate == source.PartyTemplate, "explicit ratios beat recommendation");
source.PartyTemplate = new PAICustomTemplate { UpgradeTargets = new Roster(FormationClass.Ranged) };
Copy(source, "PAIrkbpwijb").Apply(target, true);
Check(target.Composition.Ranged == 1f && target.Composition.Infantry == 0, "template compatibility");
source.PartyTemplate = null;
Copy(source, "PAIrkbpwijb").Apply(target, true);
Check(target.PartyTemplate == null, "no template clears template");

Check(new PartyComposition(1, 1, 1, 0).Percentages().SequenceEqual([34, 33, 33, 0]), "thirds");
Check(new PartyComposition(float.NaN, -1, 0, 0).Percentages().SequenceEqual([25, 25, 25, 25]), "invalid ratios");
var partial = new PartyComposition(.4f, .1f, 0, 0);
partial.NormalizeRatios();
Check(partial.Infantry == .8f && partial.Ranged == .2f, "old partial targets normalized");
var fractional = new PartyComposition(1f / 3, 1f / 3, 1f / 3, 0);
fractional.NormalizeRatios();
Check(fractional.Ranged == 1f / 3, "valid fractional settings remain unchanged");
int combinations = 0;
foreach (var initial in new int[][] { [35, 30, 20, 15], [100, 0, 0, 0], [34, 33, 33, 0] })
for (int mask = 0; mask < 16; mask++)
for (int changed = 0; changed < 4; changed++)
for (int value = -1; value <= 101; value++)
{
    bool[] locked = Enumerable.Range(0, 4).Select(i => (mask & (1 << i)) != 0).ToArray();
    int[] result = CompositionPercentages.Adjust(initial, locked, changed, value);
    Check(result.Sum() == 100 && result.All(n => n is >= 0 and <= 100), "sum and bounds");
    Check(Enumerable.Range(0, 4).All(i => !locked[i] || result[i] == initial[i]), "locks");
    if (!locked[changed] && locked.Count(x => !x) > 1)
    {
        int capacity = 100 - initial.Where((_, i) => locked[i]).Sum();
        Check(result[changed] == Math.Clamp(value, 0, capacity), "requested slider value");
    }
    combinations++;
}
Console.WriteLine($"Order, clipboard and composition tests passed ({combinations} slider combinations).");
