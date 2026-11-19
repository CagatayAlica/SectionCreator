# Reproducing the compiled MATLAB CUFSM validation

This validation executes the real numerical code packaged in the official CUFSM v5.66 Apple-silicon standalone. It does not translate the MATLAB code a second time and does not use C# results as input.

## Why MATLAB Runtime is enough here

MATLAB Runtime can execute code that was previously packaged by MATLAB Compiler; it cannot run arbitrary `.m` files. The official CUFSM v5.66 download is compiled with MATLAB R2025b (MCR ABI 25.2.0), so the matching R2025b Runtime is sufficient to execute it without a MATLAB license.

This would normally test only v5.66. For the solver path in this repository, however, the v5.66 tag and current CUFSM main commit have the exact same `analysis/` Git tree and no changed files under `analysis/`. Thus the compiled run is evidence for the current numerical core used by `stripmain`, while later GUI/interface behavior remains outside that equivalence claim.

Official background:

- [MATLAB Runtime overview](https://www.mathworks.com/help/compiler/matlab-runtime.html)
- [Install and configure MATLAB Runtime](https://www.mathworks.com/help/compiler/install-the-matlab-runtime.html)
- [Apple silicon requirements](https://www.mathworks.com/support/requirements/apple-silicon.html)
- [CUFSM v5.66 release](https://github.com/thinwalled/cufsm-git/releases/tag/v5.66)

## Tested environment

- Apple Silicon macOS
- official CUFSM v5.66 standalone
- MATLAB Runtime R2025b Update 1 (`25.2.0.3042426`)
- Amazon Corretto 11 configured for the Runtime
- Xcode command-line C++ compiler
- the repository's pinned SciPy environment for MAT/JSON conversion and plots

The packaged component declares `need_java=1`. On Apple Silicon, MathWorks requires a Java 11 runtime such as Amazon Corretto 11. Configure it with the Runtime's `matlab_jenv` utility if component initialization reports a JVM error.

## One-command run

With the official app and Runtime in their default locations:

```bash
./scripts/run-matlab-runtime-validation-macos.sh
```

Optional path overrides:

```bash
CUFSM_COMPILED_APP=/path/to/CUFSMv566.app \
MATLAB_RUNTIME_ROOT=/path/to/MATLAB_Runtime/R2025b \
./scripts/run-matlab-runtime-validation-macos.sh
```

The script performs these auditable steps:

1. regenerates axial and bending MAT inputs from the committed historical Python JSON;
2. compiles the small open-source host in `validation/matlab-runtime-host/` against the installed Runtime headers;
3. starts that host as a temporary macOS application, which is required by the MATLAB Runtime Cocoa run loop;
4. initializes the extracted official CUFSM component and invokes its packaged `stripmain` function with `mclFeval`;
5. saves raw `curve` and `shapes` MAT results;
6. normalizes the first 10 modes at all 74 lengths and performs the MATLAB–Python–C# comparison.

The host only supplies arguments and captures outputs. It neither modifies the official component nor contains a second finite-strip implementation.

## Outputs and integrity

Generated raw files are placed in `artifacts/matlab-output/` and intentionally ignored by Git. The committed normalized evidence is:

- `artifacts/matlab/matlab_compiled_reference.json` — 74 lengths × 10 modes for both cases plus provenance;
- `artifacts/matlab-comparison/matlab_comparison_summary.json` — tolerances and maximum errors;
- `artifacts/matlab-comparison/matlab_curve_comparison.csv` — all signature points;
- `artifacts/matlab-comparison/matlab_comparison_axial.{png,svg}`;
- `artifacts/matlab-comparison/matlab_comparison_bending.{png,svg}`;
- `artifacts/matlab-comparison/matlab_comparison_report.md`.

The normalized JSON records the official installer hash, raw MAT hashes, release/current Git commits, both `analysis/` tree IDs, component manifest signature, Runtime version, and execution architecture.

## Full MATLAB alternative

If the CUFSM numerical source changes after v5.66, Runtime alone is no longer sufficient to validate the newer `.m` files. Use full MATLAB or MATLAB Online and run:

```matlab
validation/export_matlab_reference
```

That source-level route is retained in the repository for future changes. It was not necessary for the captured result because the relevant current source tree is byte-for-byte identical to the v5.66 analysis tree.
