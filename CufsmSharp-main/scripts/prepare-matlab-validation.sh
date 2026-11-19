#!/usr/bin/env bash
set -euo pipefail

project_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
workspace_dir="$(cd "$project_dir/.." && pwd)"
python_bin="${CUFSM_PYTHON:-$workspace_dir/.venv/bin/python}"

cd "$project_dir"
mkdir -p artifacts/matlab-output
"$python_bin" validation/build_matlab_gui_inputs.py \
  --reference artifacts/reference/python_reference.json \
  --output artifacts/matlab-input

echo "MATLAB/CUFSM input files are ready under artifacts/matlab-input/."
echo "Load and solve both files with the official CUFSM v5.66 standalone app."
echo "Save the results as artifacts/matlab-output/matlab_result_axial.mat and matlab_result_bending.mat."
