#!/usr/bin/env bash
set -euo pipefail

project_dir="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
runtime_root="${MATLAB_RUNTIME_ROOT:-/Applications/MATLAB/MATLAB_Runtime/R2025b}"
cufsm_app="${CUFSM_COMPILED_APP:-/Applications/cufsm566/application/CUFSMv566.app}"
component_dir="$cufsm_app/Contents/Resources/CUFSMv566_mcr"
main_menu="$cufsm_app/Contents/Resources/Base.lproj/MainMenu.nib"
host_source="$project_dir/validation/matlab-runtime-host/CufsmRuntimeHost.cpp"
host_plist="$project_dir/validation/matlab-runtime-host/Info.plist"
input_dir="$project_dir/artifacts/matlab-input"
output_dir="$project_dir/artifacts/matlab-output"

for required_path in \
    "$runtime_root/extern/include/mclmcrrt.h" \
    "$runtime_root/runtime/maca64/libmwmclmcrrt.dylib" \
    "$component_dir" \
    "$main_menu" \
    "$host_source" \
    "$host_plist"; do
    if [[ ! -e "$required_path" ]]; then
        echo "Required MATLAB/CUFSM file not found: $required_path" >&2
        exit 1
    fi
done

command -v clang++ >/dev/null
command -v open >/dev/null
command -v ditto >/dev/null

"$project_dir/scripts/prepare-matlab-validation.sh"
mkdir -p "$output_dir"

temp_dir="$(mktemp -d "${TMPDIR:-/tmp}/cufsm-runtime-validation.XXXXXX")"
trap 'rm -rf -- "$temp_dir"' EXIT
host_app="$temp_dir/CufsmRuntimeHost.app"
mkdir -p "$host_app/Contents/MacOS" "$host_app/Contents/Resources/Base.lproj"
ditto "$host_plist" "$host_app/Contents/Info.plist"
ditto "$main_menu" "$host_app/Contents/Resources/Base.lproj/MainMenu.nib"

clang++ \
    -std=c++17 \
    -DTARGET_API_VERSION=800 \
    -I"$runtime_root/extern/include" \
    "$host_source" \
    -L"$runtime_root/runtime/maca64" \
    -Wl,-rpath,"$runtime_root/runtime/maca64" \
    -lmwmclmcrrt \
    -o "$host_app/Contents/MacOS/CufsmRuntimeHost"

run_case() {
    local case_name="$1"
    local input_path="$input_dir/matlab_input_${case_name}.mat"
    local output_path="$output_dir/matlab_result_${case_name}.mat"
    rm -f -- "$output_path" "$output_path.log"
    open -W -n "$host_app" --args "$component_dir" "$input_path" "$output_path"
    if [[ ! -s "$output_path" ]]; then
        if [[ -f "$output_path.log" ]]; then
            cat "$output_path.log" >&2
        fi
        echo "Compiled CUFSM did not produce $output_path" >&2
        exit 1
    fi
    echo "Compiled CUFSM result: $output_path"
}

run_case axial
run_case bending
"$project_dir/scripts/compare-matlab-validation.sh"
