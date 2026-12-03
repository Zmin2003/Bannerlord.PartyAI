# Bannerlord.PartyAI — v1.5.7 Streamline & Hardening Specification

## 1. Goal & Target Platform

- **Target Bannerlord version**: `v1.5.7` ONLY (`supported-game-versions.txt` contains only `v1.5.7`).
- **Build & SDK upgrades** (aligned with upstream `adwitkow/Bannerlord.PartyAI` `8ab77a2`):
  - `Bannerlord.BuildResourcesLite.Sdk` -> `1.2.3.41`
  - `Harmony.PatchBuilder` -> `1.3.0.11` (with `PrivateAssets="all"` & `IncludeAssets`)
  - `Bannerlord.ModuleManager.Source` -> `6.0.251`
  - Remove `Newtonsoft.Json` package reference.
  - `_Module/SubModule.xml`: omit brittle `DependentVersion` / `version` attributes on `Bannerlord.Harmony` and `Bannerlord.UIExtenderEx` (upstream `6eb8c10`).
  - `build/BuildResources.props`: remove outdated 1.4 conditional-branch comment; keep `ModuleId` and `ModuleName`.

## 2. Features to Remove Completely

1. **Direct Map Control / Control Assumption (`Alt+X`)**:
   - Delete `CampaignBehaviors/ControlAssumptionBehavior.cs`, `CampaignBehaviors/AiBehaviors/ControlAssumption/AttackPartyBehavior.cs`, `Patches/MobilePartyPatches.cs`.
   - Remove registrations & tick handlers in `SubModule.cs`, keybind fields & `SyncData` in `PartyAIClanPartySettingsManager.cs`, key selectors in `PartyAIModOptionsVM.cs` and `PartyAIModOptions.xml`.
   - Keep `PartyAiOrderType.AttackParty` enum slot intact (save-enum index stability), clear any legacy `AttackParty` orders/queue items on `OnSessionLaunched`, and let `OrderVerbalizer` fall back to `NoActiveOrder` / `NoOrdersInQueue`.
2. **Bannerlord 1.4.x Legacy Compatibility & Clan Screen Injection**:
   - Remove all `#if LOWER_THAN_1_5` / `#if !LOWER_THAN_1_5` blocks.
   - Delete `Models/PAISettlementGarrisonModel.cs`, `Mixins/ClanPartyItemVMMixin.cs`, `Mixins/ClanPartiesVMMixin.cs`, `PrefabExtensions/ClanPartiesPrefabExtension.cs`, `_Module/GUI/ClanPartiesInject.xml`, `Patches/GauntletClanScreenPatches.cs`.
   - Remove `CachedPartyObjective` from `PartyAiEntitySettings.cs` (retiring `[SaveableProperty(9)]`; keep `PartyAiSaveCompatibilityPatches.cs` intact to safely load legacy saves with `LocalSaveId == 9`).
3. **Online HTTPS JSON Template Import**:
   - Delete `Domain/TemplateImportService.cs`, `ViewModels/Dialogs/ImportTemplate.cs`, `template.example.json`.
   - Remove `TemplateImportService.Tick()` in `SubModule.cs`, `ImportTemplateText` / `ImportTemplateHint` / `ImportPartyTemplate` in `PartyAIControlsMenuVM.cs`, button in `PartyAIControlsMenu.xml`, and `Newtonsoft.Json` in `.csproj`.
4. **Town Management & Automated Settlement Defense**:
   - Delete:
     - `CampaignBehaviors/TownManagementBehavior.cs`
     - `CampaignBehaviors/AutoDefenseBehavior.cs`
     - `Domain/AutoDefense/GarrisonTransferService.cs`
     - `Models/TownManagementOptions.cs`, `Models/TownManagementSettlementSettings.cs`, `Models/TownManagementStrategy.cs`, `Models/AutoGovernorMode.cs`, `Models/TownDefensePriority.cs`, `Models/TownGovernorAssignmentState.cs`, `Models/AutoDefenseAssignment.cs`
     - `ViewModels/TownManagementOptionsVM.cs`, `ViewModels/MenuOptionVMs/PartyAITownOptionsVM.cs`
     - `ViewModels/Dropdowns/AutoGovernorModeDropdownVM.cs`, `ViewModels/Dropdowns/TownDefensePriorityDropdownVM.cs`, `ViewModels/Dropdowns/TownManagementStrategyDropdownVM.cs`
     - `_Module/GUI/Prefabs/PartyAITownManagementOptions.xml`, `_Module/GUI/Prefabs/PartyAITownOptions.xml`
   - Remove `AutomationToken`, `TryBeginAutomaticOrder`, `TryRestoreAutomaticOrder`, `AbandonAutomaticOrder`, and `RemoveAutomaticOrderFromQueue` dead code from `PartyAiEntitySettings.cs` and `PartyAiOrder.cs`.
   - Remove TownManagement / AutoDefense references from `SubModule.cs`, `PAISaveableTypeDefiner.cs` (do NOT reuse class IDs `6..9` or enum IDs `1004..1006`), `PAInformationManager.cs`, `PartyAIControlsMenuVM.cs`, `PartyAIControlsMenuSettlementVM.cs`, `PartyAIControlsMenu.xml`, `CopyPaste.cs`, `RecruitmentBehavior.cs`, and `LeaveTroopsToSettlementActionPatch.cs`.
5. **Clan-Party Toggles Duplicated by Native Bannerlord 1.5**:
   - Bannerlord 1.5 natively provides `Hero.CanRaid`, `Hero.CanDonateTroopsToGarrison`, and `Hero.CanJoinArmy` in the Clan screen.
   - Remove `AllowJoinArmies`, `AllowDonateTroops`, and `AllowRaidVillages` from `PartyAiEntitySettings.cs` (retiring `[SaveableProperty(2, 3, 4)]` without reusing those IDs), `PartyAIPartyOptionsVM.cs`, and `PartyAIPartyOptions.xml`.
   - Delete `Domain/CallingToArmy.cs` and `Models/PAIArmyManagementCalculationModel.cs` (and its registration/validation in `SubModule.cs`), because their sole purpose was `AllowJoinArmies` + `AutoDefenseBehavior`. (Keep `MapBarVMPatches.cs` and `ArmyManagementVMPatches.cs` so independent/mercenary players can still form clan armies.)
   - Remove raid-blocking from `AiMilitaryBehaviorPatches.cs` (keep `AllowSieging`) and `PreventIllegalMovesInArmyBehavior.cs` (keep `!AllowSieging` army-leave logic).
   - Remove donate-blocking from `GarrisonTroopsCampaignBehaviorPatches.cs` and `LeaveTroopsToSettlementActionPatch.cs` (keep `AllowTakeTroopsFromSettlement` taking limits).

## 3. Upstream Fixes to Merge (`adwitkow/Bannerlord.PartyAI` `d95abf1..8ab77a2`)

1. **Template CRUD Modal Rewrite (fixes Retinues crash)**:
   - Replace `CreateTemplate.cs`, `DeleteTemplate.cs`, `FineTune.cs`, `SelectTemplate.cs`, `ViewTemplate.cs` with `Modal.cs`, `AssignTemplateModal.cs`, `DeleteTemplateModal.cs`, `FineTuneTemplateModal.cs`, `NewTemplateModal.cs`.
   - Use localized `new TextObject("{=PATZD6SvrZr}No Template").ToString()` instead of hardcoded `"None"` in `Modal.CreateTemplateInquiryElements`.
   - Remove `SubModule.PartySettingsManager.AddPartyTemplate(this)` from `PAICustomTemplate` constructor; callers (`NewTemplateModal`, `BuiltinTemplateCatalog`) register explicitly.
   - Replace every `GameTexts.FindText("str_confirm")` with `GameTexts.FindText("str_ok")`.
   - Update `VMUtilities.OpenPartyScreen` and `IsTemplateRosterValid(TroopRoster)`.
2. **Party AI & Order Behavior Fixes**:
   - `PartyOrderBehaviorBase.cs`: guard starving parties (`GetNumDaysForFoodToLast() <= 3`) ONLY after verifying the order is relevant; pick `max` score in `AddBehaviorScore` instead of summing.
   - `PatrolClanLandsBehavior.cs`: adopt upstream target-variety & blacklist cooldown logic, **fixing upstream's bug** where `TickAllTargets()` ran on every party's `DailyTickPartyEvent` (use `CampaignEvents.DailyTickEvent` for ticking/cleaning `_daysTargetingDictionary` and guard null `ActualClan` / `Settlements`).
   - `RecruitmentBehavior.cs`: lower `RecruitmentSettlementCooldownDays` to `3`, deduplicate visit log entries, clear party visit log on `StopOrder`.
   - `Domain/Navigation.cs`: take up to 5 closest settlements and pick randomly (`fewClosest[MBRandom.RandomInt(fewClosest.Length)]`) — **fixing upstream's bug** that always skipped to `Length - 1`.
   - `Domain/Recruitment.cs`: do not require `mobileParty.PartyTradeGold >= recruitmentCost` when scanning settlements for eligible volunteers (check wage budget only); retain null safety.
   - `Patches/AiVisitSettlementBehaviorPatches.cs`: suppress vanilla recruitment scoring when `RecruitFromTemplate` order is active; add `FillSettlementsToVisitWithDistancesAsDays` postfix with null-safe cached reflection (`IsSuitableMethod`, `GetNavigationMethod`, `Settlement` field) to stop edge-of-range ping-pong.
   - `Models/PartyAiBattleRewardModel.cs`: add and register `BattleRewardModel` decorator excluding managed parties from looting prisoners that violate `AllowRecruitment` / template / composition, with full null guards.
   - `PartyAIClanPartySettingsManager.cs`: remove `ApplyTemplate` mutation during `SyncData` (upstream `f2adcfa`; keep null-repair in `OnSessionLaunched`), remove dead `AIRecruitCulture` if present.
   - `Models/PAITroopUpgradeModel.cs` & `Models/PAIPrisonerRecruitmentCalculationModel.cs`: merge upstream cleanup while preserving null guards.

## 4. Bug Fixes, Null Hardening & AI Control Enhancements

1. **Critical Bug Fixes**:
   - `GarrisonTroopsCampaignBehaviorPatches.cs`: add missing `using System;` (fixes current build error) and keep only take-troop patches.
   - `LeaveTroopsToSettlementActionPatch.cs`: fix missing `IsHeroManageable` check in `TakeTroopsFromGarrisonPrefix` (currently blocks ALL unmanaged NPC lords in Calradia from taking garrison troops!) and verify `AllowTakeTroopsFromSettlement && AllowRecruitment`.
   - `PAInformationManager.cs` & `SubModule.cs`: prevent leaking 3 `GlobalLayer` instances on every campaign load (`InformationManager ??= new()`), remove duplicate `UnloadSpriteCategories()` calls, and only unpause / unregister state in `CloseQuery()` when `_movie != null`.
   - `PartyAITroopRecruiter.cs`:
     - Fix `DismissUnwantedTroops` over-dismissal bug (track remaining per-formation overage and decrement per dismissed troop).
     - Fix caravan troop conversion funding: when converting troops for a caravan (`party.MobileParty?.IsCaravan == true`), use `MobileParty.PartyTradeGold` while keeping a safe trade-capital reserve (`>= 5000` gold) instead of failing when the companion hero's personal `Hero.Gold` is `0`.
   - `Domain/PartyHorseTrading.cs`: materialize `.ToList()` before `SellItemsAction.Apply` (avoid mutating `ItemRoster` during enumeration), guard `price <= 0` against division by zero, and null-guard `Party` / `Town`.
   - `Patches/MobilePartyAiPatches.cs`: skip targets when land/sea domain mismatches (`target.IsCurrentlyAtSea != ____mobileParty.IsCurrentlyAtSea`), skip when patrolling party is starving (`<= 3` days food) or inside a settlement/siege.
   - `Patches/ArmyManagementVMPatches.cs`: null-guard `MobileParty.MainParty`, `PartiesInCart`, `item?.Party`, and only attach parties not already in `MobileParty.MainParty.Army` so vanilla kingdom army creation is not clobbered.
   - `Patches/InventoryLogicPatches.cs`: cache `TroopRoster.OwnerParty` `PropertyInfo` in a `static readonly` field.
   - `Patches/PartyVMPatches.cs`: null-guard `__instance?.PartyScreenLogic` and `DoneHint`.
   - `ViewModels/MenuOptionVMs/PartyAIPartyOptionsVM.cs` & `PartyAICaravanOptionsVM.cs`: null-guard `AutomationLevelDropdown.SortOptions.SelectedItem`.

2. **Built-in Templates (`Domain/BuiltinTemplateCatalog.cs`)**:
   - Bump IDs & labels from `v1.5.2` to `v1.5.7` (`StrongestTemplateId`, `CultureTemplateId(string cultureId)` helper).
   - Register templates explicitly via `manager.AddPartyTemplate(template)`.
   - Add War Sails `nord` culture recommended composition alongside the 6 classic cultures.

3. **Companion Auto-Equip (`Domain/HeroEquipmentOptimizer.cs` — KEEP & ENHANCE)**:
   - Keep `HeroEquipmentOptimizer` wired into `SettlementAutomationBehavior` (Full automation level + post-loot).
   - Respect player-locked inventory items on `MobileParty.MainParty` via `Campaign.Current?.GetCampaignBehavior<IViewDataTracker>()?.GetInventoryLocks()`.
   - Validate `EquipmentIndex.HorseHarness`: require a horse equipped in `EquipmentIndex.Horse` and matching `Monster.FamilyType` (prevents horse barding on camels or vice versa).
   - Null-guard `hero.BattleEquipment`, `current.Item`, `element.EquipmentElement.Item`, and improve horse scoring (include speed/maneuver/charge/HP alongside tier/value).

4. **Profit-Oriented Auto-Caravans (`CampaignBehaviors/PartyAutoCreationBehavior.cs` + `Patches/CaravansCampaignBehaviorPatches.cs` — KEEP & ENHANCE)**:
   - Fix companion removal bug: only call `LeaveSettlementAction.ApplyForCharacterOnly(leader)` if `leader.CurrentSettlement != null && leader.PartyBelongedTo == null` (never on a companion inside `MobileParty.MainParty`).
   - Allow forming caravans from BOTH:
     1. Eligible companions in `MobileParty.MainParty` when `MainParty` is inside a safe, non-hostile, non-besieged town, OR
     2. Idle eligible clan heroes/companions already waiting in safe, non-hostile, non-besieged towns (so caravans keep spinning up and replacing captured ones even while the player is campaigning!).
   - Prefer higher-prosperity safe towns and score leaders by `Trade * 3 + Scouting * 2 + Tactics + Riding`, excluding heroes explicitly reserved in `_autoCreateClanPartiesRoster` when `_autoCreateClanParties` is enabled (unless no other candidate exists? Better: exclude heroes reserved for war parties when `_autoCreateClanParties` is enabled and roster is non-empty).
   - Safe naval caravan check: only use naval caravan if `settlement.HasPort` AND `CaravanHelper.GetRandomCaravanTemplate(settlement.Culture, _autoCreateEliteCaravans, isLand: false)` is non-null (falls back cleanly to land caravan when War Sails naval templates aren't active).
   - Check `CaravanPartyComponent.CreateCaravanParty(...) != null` BEFORE charging `GiveGoldAction`.
   - Assign culture template using `BuiltinTemplateCatalog.CultureTemplateId(settlement.Culture.StringId)` (never hardcoded `v1.5.2`) and default caravan settings cleanly.
   - `CaravansCampaignBehaviorPatches.cs`: for managed player caravans, strongly discourage routing to besieged towns (`settlement.IsUnderSiege`) or hostile faction towns (`FactionManager.IsAtWarAgainstFaction`), improving caravan survival and steady profit.

5. **Battle AI Commander & Siege Avoidance (`MissionBehaviors/`)**:
   - `BattleAICommanderBehavior.cs`: guard `!Mission.IsNavalBattle && !Mission.IsNavalRaidBattle` (avoid overriding naval ship command); clear state in `OnEndMission`/`OnRemoveBehavior`; guard `team == null`, `CachedClosestEnemyFormation == null`, and `float.IsInfinity`/`< 0f` in `ApplyFireDiscipline`; align `EnhancedBattleAi` fallback with `AutoDelegateBattleCommand` (`true`).
   - `SmartPlayerTactic.cs`: null-guard `Team?.QuerySystem`, `formation.QuerySystem`, `SetBehaviorWeight` return values, and `NaN`/`Infinity`/`< 0f` distances.
   - `SiegeArtilleryAvoidanceBehavior.cs`: use instance `Mission.MainAgent` instead of static `Mission.Current.MainAgent`, null-guard `Mission.MissilesList` and `playerTeam.TeamAgents`.

## 5. Deterministic Verification & Acceptance Criteria

All changes are complete ONLY when `./scripts/verify.sh` exits `0`:
1. `dotnet build Bannerlord.PartyAI/Bannerlord.PartyAI.csproj -c Release` succeeds with **0 errors** and **0 enforced C# warnings** (`CS0168, CS0219, CS0414, CS0649, CS8600..CS8604, CS8618`).
2. `dotnet run scripts/verify_targets.cs` verifies 100% of string Harmony patches, reflection targets, nested types, and ViewModelMixins against Bannerlord `v1.5.7` reference assemblies.
3. `python3 scripts/verify_xml_and_l10n.py` passes:
   - `supported-game-versions.txt` is `v1.5.7` only.
   - All XML files under `_Module/` parse cleanly.
   - `EN/str_english.xml` and `CNs/str_schinese.xml` have 100% key parity, 0 duplicate keys, 0 missing `PA*` tokens, and 0 orphan keys.
   - Zero banned references (`LOWER_THAN_1_5`, `ControlAssumptionBehavior`, `TemplateImportService`, `TownManagementBehavior`, `AutoDefenseBehavior`, `AllowJoinArmies`, `AllowDonateTroops`, `AllowRaidVillages`, `Newtonsoft.Json`, `str_confirm`, etc.).
4. `README.md` accurately documents the streamlined `v1.5.7` mod.
5. Independent `spec-reviewer` subagent reviews `git diff master...HEAD` against `SPEC.md` and reports **PASS** (zero correctness/save-compat/null-safety gaps).
