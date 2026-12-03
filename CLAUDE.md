# Bannerlord.PartyAI (AI Commander CN)

Bannerlord `v1.5.7` single-player mod (fork of `adwitkow/Bannerlord.PartyAI`).

## Commands

- Full verification (build + 1.5.7 Harmony/reflection metadata check + XML/l10n parity + dead-code guard):
  ```bash
  ./scripts/verify.sh
  ```
- Compile only (Release, matches CI):
  ```bash
  dotnet build Bannerlord.PartyAI/Bannerlord.PartyAI.csproj -c Release
  ```
- Inspect Bannerlord 1.5.7 reference assembly metadata:
  ```bash
  dotnet run scripts/verify_targets.cs -- --dump <TypeName>
  ```

## Project Decisions (Not Inferable From Code Alone)

- **Repository ownership & sync direction**: Independently maintained personal repository (`Zmin2003/Bannerlord.PartyAI`). All custom development happens here; **never** push or open PRs to upstream `adwitkow/Bannerlord.PartyAI` — only pull/merge selected upstream fixes one-way into this repository.
- **Target game version**: `v1.5.7` only (`supported-game-versions.txt`). Do not add `#if LOWER_THAN_1_5` or pre-1.5 compatibility branches.
- **Intentionally removed features** (do not re-introduce):
  - Direct map control / Control Assumption (`Alt+X`).
  - Online HTTPS JSON template import (`TemplateImportService`, `Newtonsoft.Json`).
  - Town management & automated settlement defense (`TownManagement`, `AutoDefense`, `GarrisonTransferService`).
  - Clan-party toggles duplicated by native Bannerlord 1.5 (`AllowRaidVillages`, `AllowDonateTroops`, `AllowJoinArmies`); native `Hero.CanRaid`, `Hero.CanDonateTroopsToGarrison`, and `Hero.CanJoinArmy` own those behaviors.
  - Pre-1.5 Clan screen UI injection (`ClanPartyItemVMMixin`, `ClanPartiesPrefabExtension`, `ClanPartiesInject.xml`, `GauntletClanScreenPatches`).
- **Kept & prioritized CN-fork features**:
  - Core party/caravan/garrison templates, composition ratios, recruitment, orders, and horse buying.
  - Built-in optimal templates (`BuiltinTemplateCatalog`) & custom template CRUD modals.
  - Settlement automation (`SettlementAutomationBehavior`, `PlayerTroopUpgrader`) including companion auto-equip (`HeroEquipmentOptimizer`).
  - Profit-oriented automatic caravan creation and safer caravan trading (`PartyAutoCreationBehavior`, `CaravansCampaignBehaviorPatches`).
  - Battle AI Commander, adaptive field tactic, and siege artillery avoidance (`MissionBehaviors/`).
  - Full English (`EN`) and Simplified Chinese (`CNs`) localization parity.

## Gotchas

- `Bannerlord.BuildResourcesLite.Sdk` derives `LOWER_THAN_1_N` constants from the first line of `supported-game-versions.txt` and prints a harmless warning when `BANNERLORD_GAME_DIR` is unset on Linux/CI.
- `PAICustomTemplate` constructors do **not** self-register with `PartyAIClanPartySettingsManager`; callers must call `manager.AddPartyTemplate(template)`.
- In `AddGameModels`, always use the generic `starter.AddModel<TModel>(new TDecorator())` overload so TaleWorlds initializes `BaseModel`.
- `PartyAiSaveCompatibilityPatches` handles legacy saves containing retired `LocalSaveId == 9` (`CachedPartyObjective`); keep it intact and never reuse retired save IDs (see `.claude/rules/save-compat.md`).
- See `SPEC.md` for the active specification and `.claude/rules/` for scoped conventions.
