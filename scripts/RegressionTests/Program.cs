using Bannerlord.PartyAI;
using Bannerlord.PartyAI.MissionBehaviors;
using TaleWorlds.MountAndBlade;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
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
Check(source.ShouldEquipHeroes, "old saves keep auto-equip in Full Auto");
source.PreserveHeroEquipment = true;
var options = Copy(source, "PAIQnwbXcqc");
source.PreserveHeroEquipment = false;
source.SettlementAutomation = SettlementAutomationLevel.RecruitAndUpgrade;
Check(!source.ShouldEquipHeroes, "upgrades do not imply hero equipment");
source.MaxTroopTier = 4;
source.FilteredSettlements.Clear();
options.Apply(target, true);
Check(target.PreserveHeroEquipment && !target.ShouldEquipHeroes, "copy opt-out to party");
var playerSettings = new PartyAiEntitySettings(Hero.MainHero);
options.Apply(playerSettings, false);
Check(playerSettings.PreserveHeroEquipment, "copy opt-out to player");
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

TestBattle();
TestEquipment();
TestCaravans();

static void TestBattle()
{
    var behavior = new BattleAICommanderBehavior(null);
    var mission = behavior.Mission;
    void Tick(bool toggle = false)
    {
        Input.Toggle = toggle;
        mission.CurrentTime += 0.5f;
        behavior.OnMissionTick(0.5f);
        Input.Toggle = false;
    }
    Tick();
    Team team = new() { TotalPowerRatio = float.NaN };
    mission.PlayerTeam = team;
    team.Player = mission.MainAgent = new Agent(team);
    Tick();
    var manual = new Formation(team);
    var delegated = new Formation(team) { IsAIControlled = true };
    var ally = new Formation(team) { PlayerOwner = new Agent(team) };
    team.FormationsIncludingEmpty.AddRange([manual, delegated, ally]);
    mission.IsNavalBattle = true;
    Tick();
    mission.IsNavalBattle = false;
    mission.IsNavalRaidBattle = true;
    Tick();
    mission.IsNavalRaidBattle = false;
    team.Player.Active = false;
    Tick();
    Check(!manual.IsAIControlled && InformationManager.Log.Count == 0, "no naval or incapacitated delegation");
    team.Player.Active = true;
    Tick();
    Check(manual.IsAIControlled && !ally.IsAIControlled && team.Tactic != null, "retry with selectable formations only");
    Check(InformationManager.Log.Count == 1 && InformationManager.Log[0].Contains("Ctrl+M"), "invalid estimate delayed");
    team.TotalPowerRatio = 1.3f;
    var reinforcements = new Formation(team);
    team.FormationsIncludingEmpty.Add(reinforcements);
    Tick();
    Check(reinforcements.IsAIControlled, "reinforcements join delegation");
    reinforcements.SetControlledByAI(false);
    Tick();
    Check(!reinforcements.IsAIControlled && reinforcements.FiringOrder == FiringOrder.FiringOrderFireAtWill,
        "manual takeover of single formation preserved");
    Check(InformationManager.Log.Count(x => x.Contains("PAI_BATTLE_ASSESSMENT")) == 1, "exactly one valid estimate");
    Check(manual.FiringOrder == FiringOrder.FiringOrderHoldYourFire, "temporary state applied");
    var tactic = team.Tactic;
    team.Tactic = null;
    Tick();
    Check(manual.FiringOrder == FiringOrder.FiringOrderFireAtWill, "temporary state cleared on tactic change");
    team.Tactic = tactic;
    Tick();
    MBCommon.IsPaused = true;
    Tick(true);
    MBCommon.IsPaused = false;
    Check(manual.IsAIControlled, "pause blocks hotkey");
    Tick(true);
    Tick();
    Check(!manual.IsAIControlled && delegated.IsAIControlled && !ally.IsAIControlled && team.Tactic == null,
        "restores only changed controls, no redelegation");
    Check(manual.FiringOrder == FiringOrder.FiringOrderFireAtWill, "temporary order restored");
    behavior = new(null) { Mission = mission };
    Tick(true);
    Check(manual.IsAIControlled, "first frame toggle is not double applied");
    behavior.OnRemoveBehavior();
    Check(!manual.IsAIControlled && team.Tactic == null, "early removal restores command");
    behavior = new(new() { AutoDelegateBattleCommand = false }) { Mission = mission };
    Tick();
    Check(!manual.IsAIControlled, "auto disabled");
    team.IsPlayerGeneral = false;
    Tick(true);
    Check(manual.IsAIControlled && team.Tactic == null, "limited command does not install a team tactic");
    Tick(true);
    Check(!BattleDecisions.ShouldPress(PowerBracket.Balanced, 1, 10), "small enemy count alone is insufficient");
    Check(BattleDecisions.ShouldPress(PowerBracket.Balanced, 25, 10), "relative headcount");
    Check(BattleDecisions.UpdateBracket(PowerBracket.Advantaged, 1.19f) == PowerBracket.Advantaged
        && BattleDecisions.UpdateBracket(PowerBracket.Advantaged, 1.14f) == PowerBracket.Balanced
        && BattleDecisions.UpdateBracket(PowerBracket.Disadvantaged, .86f) == PowerBracket.Disadvantaged
        && BattleDecisions.UpdateBracket(PowerBracket.Disadvantaged, .91f) == PowerBracket.Balanced, "bracket stability");
    foreach (float ratio in new[] { 0, -1, float.NaN, float.PositiveInfinity, float.MaxValue })
        Check(!BattleDecisions.TryEstimate(1, 1, ratio, out _), "invalid estimate");
    Check(!BattleDecisions.TryEstimate(0, 3, 1f, out _) && !BattleDecisions.TryEstimate(3, 0, 1f, out _),
        "do not announce before deployment counts exist");
    Console.WriteLine("Battle command lifecycle and decision tests passed.");
}

static void TestEquipment()
{
    var party = MobileParty.MainParty;
    var clan = Hero.MainHero.Clan;
    var hero = new Hero { PartyBelongedTo = party, Clan = clan, Level = 25 };
    var other = new Hero { PartyBelongedTo = party, Clan = clan, Level = 5 };
    var guest = new Hero { PartyBelongedTo = party, Level = 90 };
    var child = new Hero { PartyBelongedTo = party, Clan = clan, Level = 80, IsChild = true };
    Hero.MainHero.PartyBelongedTo = party;
    party.MemberRoster.AddRange([new(Hero.MainHero), new(guest), new(child), new(other), new(hero), new(hero)]);
    var slot = EquipmentIndex.Head;
    var old = new EquipmentElement(new("old", slot, 10), new("fine", 1));
    hero.BattleEquipment[slot] = old;
    var expensive = new EquipmentElement(new("expensive", slot, 10, 1000000));
    var same = new EquipmentElement(new("same", slot, 11, 1000000));
    var best = new EquipmentElement(new("winner", slot, 8), new("great", 5));
    var locked = new EquipmentElement(best.Item, new("rare", 12));
    var baseLocked = new EquipmentElement(new("reserve", slot, 50), new("fine", 4));
    var quest = new EquipmentElement(new("quest", slot, 90), IsQuestItem: true);
    var bound = new EquipmentElement(new("bound", slot, 100) { IsTransferable = false });
    var mount = new EquipmentElement(new("horse", EquipmentIndex.Horse, 4) { HorseComponent = new(new(1)) });
    var stock = party.ItemRoster;
    foreach (var item in new[] { expensive, same, best, locked, baseLocked, quest, bound, mount })
        stock.AddToCounts(item, 1);
    Check(!HeroEquipmentOptimizer.TryGetLockedItemIds(party, out var missing)
        && HeroEquipmentOptimizer.OptimizeParty(party, missing) == 0 && stock.Count == 8, "missing lock tracker fails closed");
    Campaign.Current = new() { Locks = ["winnerrare", "reserve"] };
    Check(HeroEquipmentOptimizer.TryGetLockedItemIds(party, out var locks), "lock snapshot");
    Check(HeroEquipmentOptimizer.OptimizeParty(party, locks) == 2, "one slot for each eligible hero");
    Check(hero.BattleEquipment[slot] == best && other.BattleEquipment[slot] == same,
        "strongest modified stack used once, price ignored");
    Check(guest.BattleEquipment[slot].IsEmpty && child.BattleEquipment[slot].IsEmpty
        && Hero.MainHero.BattleEquipment[slot].IsEmpty, "outside clan, child and player excluded");
    Check(stock.FindIndexOfElement(old) >= 0 && stock.FindIndexOfElement(best) < 0
        && stock.Sum(x => x.Amount) == 7, "stock conserved including modifiers");
    foreach (var item in new[] { locked, baseLocked, quest, bound, mount })
        Check(stock.FindIndexOfElement(item) >= 0, "protected items and unneeded mount retained");
    Check(HeroEquipmentOptimizer.OptimizeParty(party, locks) == 0, "repeated event is idempotent");
    var improvement = new EquipmentElement(new("new", slot, 30));
    stock.AddToCounts(improvement, 1);
    locks!.UnionWith(["winnergreat", "same"]);
    Check(HeroEquipmentOptimizer.OptimizeParty(party, locks) == 0 && stock.FindIndexOfElement(improvement) >= 0,
        "locked equipped items kept");
    stock.AddToCounts(improvement, -1);
    other.BattleEquipment[EquipmentIndex.Horse] = new(new("camel", EquipmentIndex.Horse, 2) { HorseComponent = new(new(2)) });
    other.BattleEquipment[EquipmentIndex.HorseHarness] = new(new("saddle", EquipmentIndex.HorseHarness, 3) { ArmorComponent = new(2) });
    stock.AddToCounts(new(new("wrong", EquipmentIndex.HorseHarness, 12) { ArmorComponent = new(1) }), 1);
    stock.AddToCounts(new(new("invalid", EquipmentIndex.Horse, 100) { HorseComponent = new(null) }), 1);
    Check(HeroEquipmentOptimizer.OptimizeParty(party, locks) == 0, "mount family and invalid data guarded");
    Console.WriteLine("Equipment, ownership, lock and inventory conservation tests passed.");
}

static void TestCaravans()
{
    Check(CaravanBudget.Spendable(int.MinValue) == 0 && CaravanBudget.Spendable(5000) == 0
        && CaravanBudget.Spendable(5080) == 80, "reserve never underflows");
    Check(CaravanBudget.CanSpend(5100, 50, 2) && !CaravanBudget.CanSpend(5099, 50, 2)
        && !CaravanBudget.CanSpend(int.MaxValue, int.MaxValue, 2)
        && !CaravanBudget.CanSpend(5500, -1, 1), "whole batch reserve and overflow");
    Check(CaravanBudget.ConversionCost(200, 90) == 0 && CaravanBudget.ConversionCost(90, 200) == 110,
        "downgrade cannot mint caravan income");
    int Cost(bool naval) => naval ? 22000 : 15000;
    string Template(bool naval) => naval ? "ship" : "land";
    Check(CaravanBudget.SelectTemplate(true, 45000, 30000, Cost, Template, out int paid) == "land" && paid == 15000,
        "expensive ship falls back to affordable land");
    Check(CaravanBudget.SelectTemplate(true, 52000, 30000, Cost, Template, out paid) == "ship" && paid == 22000,
        "affordable port");
    Check(CaravanBudget.SelectTemplate(true, 52000, 30000, Cost, n => n ? null : "land", out paid) == "land"
        && paid == 15000, "no naval template");
    Check(CaravanBudget.SelectTemplate(false, 90000, 30000, Cost, Template, out paid) == "land", "inland launch");
    Check(CaravanBudget.SelectTemplate(true, 44999, 30000, Cost, Template, out paid) == null && paid == 0,
        "reserve would be breached");
    var mix = new PartyComposition(.5f, .5f, 0, 0);
    var delta = new PartyComposition(.21f, .19f, 0, 0).MissingTroops(mix, 100);
    Check(delta[FormationClass.Infantry] == -1 && delta[FormationClass.Ranged] == 1, "40 troops in 100 capacity need one conversion");
    for (int size = 1; size <= 100; size++)
    for (int a = 0; a <= size; a++)
    {
        var current = new PartyComposition(a / 120f, (size - a) / 120f, 0, 0);
        var diff = current.MissingTroops(mix, 120);
        Check(diff.Values.Sum() == 0 && a + diff[FormationClass.Infantry] == (size + 1) / 2,
            "integer balance preserves actual roster");
        current.Infantry += diff[FormationClass.Infantry] / 120f;
        current.Ranged += diff[FormationClass.Ranged] / 120f;
        Check(current.MissingTroops(mix, 120).Values.All(x => x == 0), "stable next visit");
    }
    Console.WriteLine("Caravan budget, launch fallback and 5,150 roster distributions passed.");
}
