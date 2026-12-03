---
paths:
  - "Bannerlord.PartyAI/ViewModels/**/*.cs"
  - "Bannerlord.PartyAI/Mixins/**/*.cs"
  - "Bannerlord.PartyAI/PrefabExtensions/**/*.cs"
  - "Bannerlord.PartyAI/_Module/GUI/**/*.xml"
  - "Bannerlord.PartyAI/_Module/ModuleData/Languages/**/*.xml"
---

- Every `{=ID}` localization token introduced or modified in C# must be updated in BOTH `EN/str_english.xml` and `CNs/str_schinese.xml`. Remove unused keys from both files when cutting UI.
- Use Bannerlord's `GameTexts.FindText("str_ok")` (not `str_confirm`) for 1.5.7 compatibility.
- Use `FirstOrDefault()` + null checks inside all modal/inquiry callbacks — never assume selection lists are non-empty or non-null.
- Every `@Property` / `Command.Click` binding in `_Module/GUI/Prefabs/*.xml` must match a live `[DataSourceProperty]` / `[DataSourceMethod]` on its backing ViewModel.
- Do not add `ClanParties` screen injections; all party controls live in the `Ctrl+P` control panel on Bannerlord 1.5.
