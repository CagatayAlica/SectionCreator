# Validation and provenance

## Outcome

CufsmSharp passes two independent reference chains:

1. the unchanged historical Python execution path in `EurocodeFunctions_V05/V02`; and
2. the real `stripmain` function inside the official MATLAB R2025b-compiled CUFSM v5.66 Apple-silicon component.

For each of the axial and bending cases, all 74 sampled half-wavelengths and the first 10 positive eigenvalues were compared. C# versus compiled MATLAB has a maximum relative difference of `2.694e-05` for axial and `2.627e-05` for bending. Both are below the declared `1.0e-04` (`0.01%`) tolerance. The four historical local/distortional minima select the same sampled half-wavelengths in MATLAB, Python, and C#.

## Source snapshots

| Source | Branch, tag, or commit | Role |
|---|---|---|
| [`CagatayAlica/EurocodeFunctions_V05`](https://github.com/CagatayAlica/EurocodeFunctions_V05) | `V02` / `b045bdb` | Historical application, inputs, and behavior |
| [`brookshsmith/pyCUFSM`](https://github.com/brookshsmith/pyCUFSM) | `master` / `955fcc9` | Python implementation lineage and comparison |
| [`thinwalled/cufsm-git`](https://github.com/thinwalled/cufsm-git) | official standalone `v5.66` / `672e0e6` | Compiled MATLAB oracle |
| [`thinwalled/cufsm-git`](https://github.com/thinwalled/cufsm-git) | `main` / `d16e281` (source version 5.75) | Current MATLAB source audit |

The v5.66 and current-main `analysis/` trees are exactly the same Git object:

```text
e7f1a1c5e526799ec21ee61caaef3f9989f2ed56
```

`git diff v5.66..HEAD -- analysis` is empty, and `analysis/stripmain.m` has the same source blob at both revisions. Post-v5.66 changes are in the interface, templates, helpers, and plotters. Consequently, the official compiled v5.66 result validates the current numerical analysis core for the direct classical `stripmain` inputs used here. This does not claim that the v5.66 and 5.75 GUIs are identical, nor does it claim a recoverable source hash for the encrypted compiled payload.

## Which source guided the C# implementation?

The governing finite-strip equations and function decomposition came from MATLAB CUFSM `analysis/`, especially `stripmain.m`, `klocal.m`, `kglocal.m`, `trans.m`, and `assemble.m`. The historical Python project supplied the exact execution contract to preserve: geometry generation, stress vectors, unit conversion, 74-length sampling, boundary condition, longitudinal term, eigenvalue count, and critical-point selection behavior.

The compiled MATLAB component was then used as an independent final oracle. In short: MATLAB for the equations, historical Python for the compatibility target, compiled MATLAB for final verification.

The old application imports `strip` and `stress_gen` from its vendored `FSA.pycufsm` package. Normalized hashes show that this package is a mixed historical pyCUFSM snapshot despite the stale `_version.py` value `0.1.3`. pyCUFSM identifies itself as a Python port of MATLAB CUFSM, and its relevant functions map directly to the MATLAB routines listed above.

## Important material-parameter distinction

The old application's `Material` object carries `E = 210,000 MPa` for its broader Eurocode model. However, `FSA/Program/BucklingAnalysis.py` independently builds the finite-strip material row with:

```text
E = 29,500 ksi
ν = 0.3
G = E / (2(1 + ν))
```

The MATLAB input, Python reference, and C# solver all use these hard-coded finite-strip values. Treating `Material.E` as the CUFSM solver modulus produces a different problem and is not a valid comparison. The finite-strip constants are now explicit in every JSON result and in the regression tests.

## Compiled MATLAB execution

The official CUFSM installer and runtime used for the captured reference were:

| Item | Evidence |
|---|---|
| CUFSM release | official v5.66 Apple-silicon standalone |
| Installer SHA-256 | `3969034b4b56e2a4dc96934caf4acfea9432c49ace0c5969973f459f6afe6c22` |
| Compiled MCR ABI | `25.2.0` / MATLAB R2025b |
| Execution runtime | MATLAB Runtime R2025b Update 1, `25.2.0.3042426` |
| Java required by component | yes; Amazon Corretto 11 |
| Solver entry | packaged `stripmain` invoked through `mclFeval` |

On this macOS 26.6.2 host, the official GUI process started but did not expose a usable visible main window. The numerical component itself was healthy. The repository's small macOS validation host loads the extracted official CUFSM component, hides figure creation, passes the same MAT variables to `stripmain`, and saves `curve` and `shapes`. It does not reimplement or patch the MATLAB solver.

MATLAB Runtime is sufficient for this test because CUFSM v5.66 is already compiled. Runtime cannot execute arbitrary current `.m` source files. Full MATLAB (or MATLAB Online) would be required if the current `analysis/` tree differed from the compiled release. Here it does not differ, which is why a trial license was unnecessary.

Raw result files are excluded from Git, but their hashes are recorded:

| Case | Raw MAT SHA-256 |
|---|---|
| Axial | `f038ddca5805c62c4d09c01da32ed7b79f23a6b88347ff796966b9dc19d7b5ff` |
| Bending | `462f4fdb9f3a077eca35559c53e8516f80b58c96a7fcf715da461b3b693f8b43` |

The normalized numerical payload is committed as [`artifacts/matlab/matlab_compiled_reference.json`](../artifacts/matlab/matlab_compiled_reference.json).

## Numerical comparison

| Case | Comparison | Signature maximum | First 10 modes maximum | Historical minima | Result |
|---|---|---:|---:|:---:|:---:|
| Axial | Python vs MATLAB | `1.492e-05` | `1.492e-05` | same | PASS |
| Axial | C# vs MATLAB | `2.694e-05` | `2.694e-05` | same | PASS |
| Bending | Python vs MATLAB | `2.312e-05` | `2.402e-05` | same | PASS |
| Bending | C# vs MATLAB | `1.836e-05` | `2.627e-05` | same | PASS |

The separate Python-versus-C# source audit still covers 47 section nodes, 13 section properties, 94 nodal stresses, 148 signature points, and 1,480 eigenvalues. Its largest relative eigenvalue difference is `5.029e-05`. Exact floating-point identity is not expected because MATLAB, SciPy, and Math.NET use different generalized-eigenvalue paths and the longest-strip matrices become poorly conditioned.

Critical values from all three solvers are:

| Loading | Mode | Half-wavelength | MATLAB | Python | C# |
|---|---|---:|---:|---:|---:|
| Axial | Local | 107.950 mm | 0.225352617136 | 0.225352617121 | 0.225352617135 |
| Axial | Distortional | 317.500 mm | 0.357701299000 | 0.357701298608 | 0.357701298523 |
| Bending | Local | 38.100 mm | 4.517565774722 | 4.517565774688 | 4.517565774728 |
| Bending | Distortional | 355.600 mm | 1.313058053073 | 1.313058049828 | 1.313058054214 |

## Reproduction

Source-independent C# regression against both committed references:

```bash
dotnet run --project tests/Cufsm.Tests/Cufsm.Tests.csproj -c Release -- \
  artifacts/reference/python_reference.json \
  artifacts/matlab/matlab_compiled_reference.json
```

Full Python/C#/source-provenance audit, with the three upstream repositories checked out beside this repository and the pinned Python environment available:

```bash
./scripts/validate.sh
```

On Apple Silicon macOS, with the official CUFSM v5.66 app and matching R2025b Runtime installed, regenerate the compiled reference and three-way comparison:

```bash
./scripts/run-matlab-runtime-validation-macos.sh
```

Environment overrides are `CUFSM_COMPILED_APP`, `MATLAB_RUNTIME_ROOT`, `MATLAB_CUFSM_SOURCE`, and `CUFSM_PYTHON`. A full MATLAB installation can instead run [`validation/export_matlab_reference.m`](../validation/export_matlab_reference.m) directly against source.

The comparison report, JSON summary, per-point CSV, and PNG/SVG plots are committed under [`artifacts/matlab-comparison/`](../artifacts/matlab-comparison/). The detailed Turkish audit is in [`REPORT_TR.md`](REPORT_TR.md).
