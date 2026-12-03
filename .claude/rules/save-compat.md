---
paths:
  - "Bannerlord.PartyAI/PAISaveableTypeDefiner.cs"
  - "Bannerlord.PartyAI/Models/PartyAiEntitySettings.cs"
  - "Bannerlord.PartyAI/CampaignBehaviors/PartyAIClanPartySettingsManager.cs"
  - "Bannerlord.PartyAI/Patches/PartyAiSaveCompatibilityPatches.cs"
---

- Never reuse retired `[SaveableProperty]` IDs on `PartyAiEntitySettings`:
  - `2` (`AllowJoinArmies` — replaced by native `Hero.CanJoinArmy`)
  - `3` (`AllowDonateTroops` — replaced by native `Hero.CanDonateTroopsToGarrison`)
  - `4` (`AllowRaidVillages` — replaced by native `Hero.CanRaid`)
  - `9` (`CachedPartyObjective` — removed in 1.5; patched in `PartyAiSaveCompatibilityPatches`)
- Never reuse retired `PAISaveableTypeDefiner` IDs:
  - Class IDs `6..9` (`TownManagementOptions`, `TownManagementSettlementSettings`, `AutoDefenseAssignment`, `TownGovernorAssignmentState`)
  - Enum IDs `1004..1006` (`TownManagementStrategy`, `AutoGovernorMode`, `TownDefensePriority`)
- Always sanitize deserialized dictionaries, lists, and nested objects (`Composition`, `OrderQueue`, `FilteredSettlements`, default settings) against `null` in `SyncData` and `OnSessionLaunched`.
