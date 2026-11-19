#!/usr/bin/env bash
set -euo pipefail

project_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
workspace_dir="$(cd "$project_dir/.." && pwd)"
python_bin="${CUFSM_PYTHON:-$workspace_dir/.venv/bin/python}"
matlab_source="${MATLAB_CUFSM_SOURCE:-$workspace_dir/cufsm-git}"
runtime_root="${MATLAB_RUNTIME_ROOT:-/Applications/MATLAB/MATLAB_Runtime/R2025b}"
cufsm_app="${CUFSM_COMPILED_APP:-/Applications/cufsm566/application/CUFSMv566.app}"
axial_result="${1:-$project_dir/artifacts/matlab-output/matlab_result_axial.mat}"
bending_result="${2:-$project_dir/artifacts/matlab-output/matlab_result_bending.mat}"
installer_archive="$workspace_dir/downloads/CUFSMv566_install.app.zip"
component_manifest="$cufsm_app/Contents/Resources/CUFSMv566_mcr/.META/manifest.xml"

cd "$project_dir"
export_args=(
  --reference artifacts/reference/python_reference.json
  --axial "$axial_result"
  --bending "$bending_result"
  --output artifacts/matlab/matlab_compiled_reference.json
  --matlab-source "$matlab_source"
  --release-tag v5.66
)
if [[ -f "$installer_archive" ]]; then
  export_args+=(--installer-archive "$installer_archive")
fi
if [[ -f "$runtime_root/VersionInfo.xml" ]]; then
  export_args+=(--runtime-root "$runtime_root")
fi
if [[ -f "$component_manifest" ]]; then
  export_args+=(--component-manifest "$component_manifest")
fi

"$python_bin" validation/export_matlab_gui_results.py "${export_args[@]}"
MPLCONFIGDIR="$project_dir/artifacts/.matplotlib" \
  "$python_bin" validation/compare_matlab_results.py \
  --python artifacts/reference/python_reference.json \
  --csharp artifacts/csharp/csharp_results.json \
  --matlab artifacts/matlab/matlab_compiled_reference.json \
  --output artifacts/matlab-comparison
