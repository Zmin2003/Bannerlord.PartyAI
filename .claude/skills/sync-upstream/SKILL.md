---
name: sync-upstream
description: Compare against upstream adwitkow/Bannerlord.PartyAI and selectively merge Bannerlord compatibility and AI bug fixes without re-introducing cut features.
disable-model-invocation: true
---

1. Ensure the working tree is clean on a feature branch (never sync directly on `master`). Remember: this repository (`Zmin2003/Bannerlord.PartyAI`) is maintained independently — **only pull/merge one-way from upstream into this repo, never push or open PRs to upstream**.
2. Configure a fetch-only `upstream` remote if not present (`git remote add upstream https://github.com/adwitkow/Bannerlord.PartyAI.git && git remote set-url --push upstream no_push`), then inspect new commits via `git fetch upstream` or `gh api repos/adwitkow/Bannerlord.PartyAI/commits?per_page=30`.
3. Skip changes that:
   - Re-add cut features (`ControlAssumption`, `#if LOWER_THAN_1_5`, `AllowJoinArmies`/`AllowDonateTroops`/`AllowRaidVillages`, `ClanPartyItemVMMixin`).
   - Overwrite self-maintained features (`MissionBehaviors`, `SettlementAutomationBehavior`, `HeroEquipmentOptimizer`, `PlayerTroopUpgrader`, `BuiltinTemplateCatalog`, profit-oriented auto-caravan creation, `CNs/str_schinese.xml`).
   - Add upstream Nexus publish IDs to `.github/workflows/publish.yml`.
4. Port AI fixes, recruitment fixes, modal fixes, and SDK/NuGet bumps cleanly into this repo, fixing any upstream bugs spotted during review.
5. Update `supported-game-versions.txt`, `BuiltinTemplateCatalog`, `EN/str_english.xml`, `CNs/str_schinese.xml`, and `README.md`.
6. Run `./scripts/verify.sh` and confirm all checks pass before committing and pushing to `origin` (`Zmin2003/Bannerlord.PartyAI`).
