---
name: verify-build
description: Run the full deterministic verification suite (Release build against Bannerlord v1.5.7, Harmony/reflection target metadata validation, XML & EN/CNs localization parity, and dead-code guards).
---

1. Run `./scripts/verify.sh` from the repository root.
2. Inspect every failing gate:
   - **Build**: fix all C# compilation errors and compiler warnings (`dotnet build Bannerlord.PartyAI/Bannerlord.PartyAI.csproj -c Release`).
   - **Harmony/Reflection Targets**: every string-referenced method, field, property, or nested type must exist in Bannerlord `v1.5.7` reference assemblies. Run `dotnet run scripts/verify_targets.cs -- --dump <TypeName>` to inspect exact 1.5.7 members.
   - **XML & Localization**: fix malformed XML, duplicate keys, missing EN/CNs translations, or orphaned localization keys in `EN/str_english.xml` and `CNs/str_schinese.xml`.
   - **Dead-code / Scope Guards**: remove any `#if LOWER_THAN_1_5` branches or references to intentionally removed features listed in `CLAUDE.md`.
3. Re-run `./scripts/verify.sh` until exit code is `0` and paste the passing summary output as evidence.
