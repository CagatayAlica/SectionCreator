# Contributing

Thank you for helping improve CufsmSharp. Contributions should preserve numerical traceability to the documented upstream equations and reference results.

## Development setup

Install the .NET 10 SDK, fork and clone the repository, then run:

```bash
dotnet restore CufsmSharp.slnx
dotnet build CufsmSharp.slnx -c Release --no-restore
dotnet run --project tests/Cufsm.Tests/Cufsm.Tests.csproj -c Release -- \
  artifacts/reference/python_reference.json \
  artifacts/matlab/matlab_compiled_reference.json
```

The last command is the fast, self-contained regression suite used by CI.

## Full provenance validation

The optional full audit regenerates the reference from the historical Python project. It requires sibling checkouts named `EurocodeFunctions_V05`, `pyCUFSM`, and `cufsm-git`, plus a Python environment compatible with the historical code (NumPy 1.26.4 and SciPy 1.11.4):

```bash
./scripts/validate.sh
```

Environment variables documented in `scripts/validate.sh` can point to differently located checkouts or Python executables.

On Apple Silicon macOS, maintainers with the official CUFSM v5.66 standalone and MATLAB Runtime R2025b installed can also regenerate the independent compiled-MATLAB evidence:

```bash
./scripts/run-matlab-runtime-validation-macos.sh
```

See `docs/MATLAB_VALIDATION.md` for prerequisites and integrity details. MATLAB and the official compiled application are validation tools only and are not product dependencies.

## Pull requests

- Keep changes focused and explain the engineering or numerical motivation.
- Add or update regression coverage when numerical behavior changes.
- Report the maximum observed difference and justify any tolerance change.
- Update documentation and third-party notices when scope or dependencies change.
- Do not commit generated `bin`, `obj`, `publish`, or local Python-environment files.

By contributing, you agree that your contribution is licensed under the repository's MIT License.
