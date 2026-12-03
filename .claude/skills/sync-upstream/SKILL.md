---
name: sync-upstream
description: Compare against upstream adwitkow/Bannerlord.PartyAI and selectively merge Bannerlord compatibility and AI bug fixes without re-introducing cut features.
disable-model-invocation: true
---

1. Ensure the working tree is clean on a feature branch (never sync directly on `master`).
2. Inspect new commits on `adwitkow/Bannerlord.PartyAI` with `gh api repos/adwitkow/Bannerlord.PartyAI/commits?per_page=30`.
3. Skip changes that:
   - Re-add cut features (`ControlAssumption`, `#if LOWER_THAN_1_5`, `AllowJoinArmies`/`AllowDonateTroops`/`AllowRaidVillages`, `ClanPartyItemVMMixin`).
   - Overwrite CN-fork features (`MissionBehaviors`, `SettlementAutomationBehavior`, `HeroEquipmentOptimizer`, `PlayerTroopUpgrader`, `BuiltinTemplateCatalog`, auto-caravan creation, `CNs/str_schinese.xml`).
   - Add upstream Nexus publish IDs to `.github/workflows/publish.yml`.
4. Port AI fixes, recruitment fixes, modal fixes, and SDK/NuGet bumps cleanly, fixing any upstream bugs spotted during review.
5. Update `supported-game-versions.txt`, `BuiltinTemplateCatalog`, `EN/str_english.xml`, and `CNs/str_schinese.xml`.
6. Run `./scripts/verify.sh` and confirm all checks pass before committing.
