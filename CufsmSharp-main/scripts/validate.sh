#!/usr/bin/env bash
set -euo pipefail

project_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
workspace_dir="$(cd "$project_dir/.." && pwd)"
python_bin="${CUFSM_PYTHON:-$workspace_dir/.venv/bin/python}"
eurocode_dir="${EUROCODE_SOURCE:-$workspace_dir/EurocodeFunctions_V05}"
pycufsm_dir="${PYCUFSM_SOURCE:-$workspace_dir/pyCUFSM}"
matlab_dir="${MATLAB_CUFSM_SOURCE:-$workspace_dir/cufsm-git}"

cd "$project_dir"
MPLCONFIGDIR="$project_dir/artifacts/.matplotlib" "$python_bin" validation/export_python_reference.py \
  --source "$eurocode_dir" \
  --output artifacts/reference

dotnet run --project src/Cufsm.Cli/Cufsm.Cli.csproj -c Release -- \
  --output artifacts/csharp

MPLCONFIGDIR="$project_dir/artifacts/.matplotlib" "$python_bin" validation/compare_results.py \
  --reference artifacts/reference/python_reference.json \
  --candidate artifacts/csharp/csharp_results.json \
  --output artifacts/comparison

python3 validation/check_provenance.py \
  --eurocode "$eurocode_dir" \
  --pycufsm "$pycufsm_dir" \
  --matlab "$matlab_dir" \
  --output artifacts/comparison/provenance_check.json

dotnet run --project tests/Cufsm.Tests/Cufsm.Tests.csproj -c Release -- \
  artifacts/reference/python_reference.json \
  artifacts/matlab/matlab_compiled_reference.json
