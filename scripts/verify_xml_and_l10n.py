#!/usr/bin/env python3
"""Deterministic XML, localization parity, and scope-guard verifier for Bannerlord.PartyAI."""

from __future__ import annotations

import pathlib
import re
import sys
import xml.etree.ElementTree as ET

ROOT = pathlib.Path(__file__).resolve().parent.parent
MOD_DIR = ROOT / "Bannerlord.PartyAI"
MODULE_DIR = MOD_DIR / "_Module"
EN_XML = MODULE_DIR / "ModuleData" / "Languages" / "EN" / "str_english.xml"
CN_XML = MODULE_DIR / "ModuleData" / "Languages" / "CNs" / "str_schinese.xml"

# Banned identifiers / directives from intentionally removed features & 1.4.x compat
BANNED_PATTERNS = [
    (r"\bLOWER_THAN_1_5\b", "1.4.x legacy preprocessor symbol"),
    (r"\bControlAssumptionBehavior\b", "Removed ControlAssumption feature"),
    (r"\bAttackPartyBehavior\b", "Removed ControlAssumption feature"),
    (r"\bTemplateImportService\b", "Removed online template import feature"),
    (r"\bTownManagementBehavior\b", "Removed TownManagement feature"),
    (r"\bAutoDefenseBehavior\b", "Removed AutoDefense feature"),
    (r"\bGarrisonTransferService\b", "Removed AutoDefense feature"),
    (r"\bPAISettlementGarrisonModel\b", "Removed 1.4.x settlement garrison model"),
    (r"\bClanPartyItemVMMixin\b", "Removed 1.4.x Clan screen mixin"),
    (r"\bAllowJoinArmies\b", "Removed toggle duplicated by Bannerlord 1.5 native Hero.CanJoinArmy"),
    (r"\bAllowDonateTroops\b", "Removed toggle duplicated by Bannerlord 1.5 native Hero.CanDonateTroopsToGarrison"),
    (r"\bAllowRaidVillages\b", "Removed toggle duplicated by Bannerlord 1.5 native Hero.CanRaid"),
    (r"\bCachedPartyObjective\b", "Removed 1.4.x CachedPartyObjective"),
    (r'GameTexts\.FindText\("str_confirm"\)', "Use str_ok instead of str_confirm for 1.5.7 compatibility"),
]


def parse_l10n_xml(path: pathlib.Path, errors: list[str]) -> dict[str, str]:
    result: dict[str, str] = {}
    try:
        tree = ET.parse(path)
    except ET.ParseError as exc:
        errors.append(f"XML parse error in {path.relative_to(ROOT)}: {exc}")
        return result

    for elem in tree.getroot().findall(".//strings/string"):
        key = elem.attrib.get("id")
        text = elem.attrib.get("text")
        if not key:
            errors.append(f"Missing string id attribute in {path.relative_to(ROOT)}")
            continue
        if key in result:
            errors.append(f"Duplicate localization id '{key}' in {path.relative_to(ROOT)}")
            continue
        if text is None:
            errors.append(f"Missing text attribute for '{key}' in {path.relative_to(ROOT)}")
            continue
        result[key] = text
    return result


def verify_panel_bindings(errors: list[str]) -> int:
    """Check mod-owned bindings in each prefab and its row/base VMs."""
    vm_source = {p.stem: p.read_text(encoding="utf-8-sig") for p in (MOD_DIR / "ViewModels").rglob("*.cs")}
    extra_vms = {
        "PartyAIControlsMenu": [name for name in vm_source if name.startswith("PartyAIControlsMenu")] + ["PartyAIOptionToggleVM"],
        "PartyAIOrderQueue": ["PartyAIOrderItemVM"],
        "PartyAIDropdown": [name for name in vm_source if name.endswith("DropdownVM")],
    }
    # These fields and hover commands belong to the game's selector/image/hint VMs.
    native_fields = {"AdditionalArgs", "Id", "ImageTypeCode", "TextureProviderName",
                     "CanBeSelected", "ItemList", "SelectedIndex", "StringItem", "Hint"}
    count = 0
    for path in sorted((MODULE_DIR / "GUI" / "Prefabs").glob("*.xml")):
        try:
            root = ET.parse(path)
        except ET.ParseError:
            continue  # Already reported by the XML pass.
        names = [path.stem + "VM", *extra_vms.get(path.stem, [])]
        if path.stem in {"PartyAIPartyOptions", "PartyAICaravanOptions", "PartyAIGarrisonOptions"}:
            names.append("PartyOptionsVMBase")
        source = "\n".join(vm_source.get(name, "") for name in names)
        fields = set(re.findall(r"\[DataSourceProperty\]\s*public\s+(?:(?:virtual|override)\s+)?[\w<>?]+\s+(\w+)", source))
        methods = set(re.findall(r"public\s+(?:(?:virtual|override)\s+)?void\s+(\w+)\(\)", source))
        for node in root.iter():
            for attribute, value in node.attrib.items():
                if attribute.startswith("Command.") or attribute == "Parameter.DoneButtonAction":
                    if value in {"ExecuteBeginHint", "ExecuteEndHint"}:
                        continue
                    if value not in methods:
                        errors.append(f"{path.name}: no public command {value}()")
                    count += 1
                elif value.startswith("@") or (attribute.endswith("DataSource") and value.startswith("{")):
                    field = value.strip("@{}").split("\\")[-1]
                    if field in native_fields:
                        continue
                    if field not in fields:
                        errors.append(f"{path.name}: unknown data source {field}")
                    count += 1
    return count


def main() -> int:
    errors: list[str] = []

    # 1. Verify supported-game-versions.txt targets v1.5.7
    versions_file = ROOT / "supported-game-versions.txt"
    if not versions_file.exists():
        errors.append("supported-game-versions.txt is missing")
    else:
        versions = [line.strip() for line in versions_file.read_text(encoding="utf-8").splitlines() if line.strip()]
        if versions != ["v1.5.7"]:
            errors.append(f"supported-game-versions.txt must contain only 'v1.5.7', found: {versions}")

    # 2. Verify all XML files under _Module are well-formed
    xml_files = sorted(MODULE_DIR.rglob("*.xml"))
    for xml_path in xml_files:
        try:
            ET.parse(xml_path)
        except ET.ParseError as exc:
            errors.append(f"Malformed XML {xml_path.relative_to(ROOT)}: {exc}")

    # 3. Localization parsing & EN <-> CNs parity
    en_keys = parse_l10n_xml(EN_XML, errors)
    cn_keys = parse_l10n_xml(CN_XML, errors)

    only_en = sorted(set(en_keys) - set(cn_keys))
    only_cn = sorted(set(cn_keys) - set(en_keys))
    if only_en:
        errors.append(f"Keys in EN missing from CNs ({len(only_en)}): {', '.join(only_en[:20])}")
    if only_cn:
        errors.append(f"Keys in CNs missing from EN ({len(only_cn)}): {', '.join(only_cn[:20])}")

    variables = re.compile(r"\{[A-Z][A-Z_0-9]*\}")
    for key in sorted(en_keys.keys() & cn_keys.keys()):
        if sorted(variables.findall(en_keys[key])) != sorted(variables.findall(cn_keys[key])):
            errors.append(f"Localization placeholders differ for {key}")

    bindings = verify_panel_bindings(errors)

    # 4. Scan all C# source files for {=ID} tokens and banned patterns
    token_re = re.compile(r"\{=([A-Za-z0-9_]+)\}")
    used_tokens: set[str] = set()
    cs_files = sorted(MOD_DIR.rglob("*.cs"))
    for cs_path in cs_files:
        if any(part in {"bin", "obj"} for part in cs_path.parts):
            continue
        content = cs_path.read_text(encoding="utf-8-sig")
        for match in token_re.finditer(content):
            token = match.group(1)
            if token != "!":
                used_tokens.add(token)

        # Strip // comments before banned-pattern scan so historical notes don't false-positive
        code_no_line_comments = re.sub(r"//.*", "", content)
        for pattern, reason in BANNED_PATTERNS:
            for m in re.finditer(pattern, code_no_line_comments):
                line_no = content.count("\n", 0, m.start()) + 1
                errors.append(f"Banned reference in {cs_path.relative_to(ROOT)}:{line_no}: {m.group(0)} ({reason})")

    # Check csproj has no Newtonsoft.Json
    csproj_path = MOD_DIR / "Bannerlord.PartyAI.csproj"
    if csproj_path.exists() and "Newtonsoft.Json" in csproj_path.read_text(encoding="utf-8"):
        errors.append("Bannerlord.PartyAI.csproj must not reference Newtonsoft.Json (online template import removed)")

    # Check all mod-owned C# localization tokens (PA*) exist in EN & CNs
    mod_tokens = {t for t in used_tokens if t.startswith("PA")}
    missing_from_en = sorted(t for t in mod_tokens if t not in en_keys)
    missing_from_cn = sorted(t for t in mod_tokens if t not in cn_keys)
    if missing_from_en:
        errors.append(f"C# localization IDs missing from EN ({len(missing_from_en)}): {', '.join(missing_from_en[:25])}")
    if missing_from_cn:
        errors.append(f"C# localization IDs missing from CNs ({len(missing_from_cn)}): {', '.join(missing_from_cn[:25])}")

    # Check orphan keys (defined in XML but unused in C# or prefabs)
    prefab_text = "\n".join(
        p.read_text(encoding="utf-8-sig")
        for p in sorted((MODULE_DIR / "GUI").rglob("*.xml"))
    )
    for match in token_re.finditer(prefab_text):
        used_tokens.add(match.group(1))

    orphan_en = sorted(set(en_keys) - used_tokens)
    orphan_cn = sorted(set(cn_keys) - used_tokens)
    if orphan_en:
        errors.append(f"Orphan localization IDs in EN ({len(orphan_en)}): {', '.join(orphan_en[:25])}")
    if orphan_cn:
        errors.append(f"Orphan localization IDs in CNs ({len(orphan_cn)}): {', '.join(orphan_cn[:25])}")

    if errors:
        print("XML / Localization / Scope verification FAILED:", file=sys.stderr)
        for err in errors:
            print(f"  - {err}", file=sys.stderr)
        return 1

    print(
        f"XML / Localization / Scope verification PASSED "
        f"({len(xml_files)} XML files, {bindings} UI bindings, {len(en_keys)} EN/CNs keys, {len(used_tokens)} referenced tokens)."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
