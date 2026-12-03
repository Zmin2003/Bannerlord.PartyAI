---
paths:
  - "Bannerlord.PartyAI/Patches/**/*.cs"
---

- Prefer typed `Harmony.PatchBuilder` expressions (`.Method(x => x.Foo(...))`) for public game methods; use string method names only for non-public targets.
- Cache every `AccessTools.Method`, `AccessTools.Field`, and `AccessTools.Property` lookup in a `static readonly` field — never reflect inside hot ticks or patch bodies.
- Guard every reflection lookup (`null` check + `Debug.Print` + early return) so a future Bannerlord update disables one patch cleanly instead of crashing module load.
- Always gate gameplay overrides with `SubModule.PartySettingsManager.IsHeroManageable(...)` or `IsManageable(...)` so unmanaged NPC lords across Calradia are never altered.
- Keep all string-based patch and reflection targets verifiable by `scripts/VerifyTargets` (run `./scripts/verify.sh`).
