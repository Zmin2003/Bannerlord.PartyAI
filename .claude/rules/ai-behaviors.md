---
paths:
  - "Bannerlord.PartyAI/CampaignBehaviors/**/*.cs"
  - "Bannerlord.PartyAI/MissionBehaviors/**/*.cs"
  - "Bannerlord.PartyAI/Domain/**/*.cs"
  - "Bannerlord.PartyAI/Models/**/*.cs"
---

- Null-guard `Campaign.Current`, `MobileParty.MainParty`, `LeaderHero`, `Party`, `Mission.Current`, `Team.QuerySystem`, and `Formation.QuerySystem` at every campaign/mission event entry point.
- Do not override party orders when a party is close to starving (`GetNumDaysForFoodToLast() <= 3`) or engaged in a map event; pick `max(previousScore, score)` instead of summing scores in `AddBehaviorScore`.
- Check land/sea compatibility (`IsCurrentlyAtSea`, `Mission.IsNavalBattle`, `Mission.IsNavalRaidBattle`, `NavigationType.None`) before issuing engage, patrol, caravan, or battle-AI commands on Bannerlord 1.5.7 / War Sails.
- In `DailyTickPartyEvent`, only mutate per-party state for the event's `party`; use `DailyTickEvent` for global decay/cleanup.
- Never silently consume player-locked inventory items (`IViewDataTracker.GetInventoryLocks()`) or quest items in `HeroEquipmentOptimizer` or `PlayerTroopUpgrader`.
- For caravan economics, pay conversion/upgrade costs safely without draining caravan trade capital or failing when a companion has 0 personal gold.
