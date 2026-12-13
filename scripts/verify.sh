#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$ROOT_DIR"

echo "==> [1/4] Building Bannerlord.PartyAI (Release)..."
dotnet build Bannerlord.PartyAI/Bannerlord.PartyAI.csproj -c Release --nologo \
  -warnaserror:CS0168,CS0219,CS0414,CS0649,CS8600,CS8601,CS8602,CS8603,CS8604,CS8618

echo "==> [2/4] Verifying Harmony & reflection targets against Bannerlord reference assemblies..."
dotnet run scripts/verify_targets.cs

echo "==> [3/4] Verifying XML well-formedness, EN/CNs localization parity, and scope guards..."
python3 scripts/verify_xml_and_l10n.py

echo "==> [4/4] Testing orders, settings, composition, command, equipment and caravan budgets..."
dotnet run --project scripts/RegressionTests -c Release

echo "==> ALL VERIFICATION CHECKS PASSED."
