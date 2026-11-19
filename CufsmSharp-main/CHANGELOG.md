# Changelog

All notable changes to this project are documented in this file. The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/) and the project uses [Semantic Versioning](https://semver.org/).

## [Unreleased]

## [1.1.0] - 2026-08-26

### Added

- Direct validation against the real `stripmain` function in the official MATLAB R2025b-compiled CUFSM v5.66 Apple-silicon component.
- Reproducible macOS MATLAB Runtime host, MAT input/export tooling, three-way comparison scripts, machine-readable results, CSV data, and PNG/SVG plots.
- Provenance proof that CUFSM v5.66 and current main share the exact same `analysis/` Git tree.

### Changed

- Finite-strip solver constants (`E = 29,500 ksi`, `ν = 0.3`, S–S, `m = 1`, 10 modes) are explicit in source, JSON output, and regression tests.
- CI now verifies CufsmSharp against both the historical Python and official compiled MATLAB references.

## [1.0.0] - 2026-08-26

### Added

- Independent C# implementation of the lipped C-section finite-strip path exercised by `EurocodeFunctions_V05/V02/Main.py`.
- Axial-compression and major-axis-bending signature curves with JSON, CSV, SVG, and text outputs.
- Automated regression comparison against the historical Python reference, covering 1,480 eigenvalues.
- Source-provenance audit linking EurocodeFunctions, pyCUFSM, and MATLAB CUFSM.
- Self-contained macOS Apple Silicon publication flow.
- Public-project documentation, licensing, contribution guidance, and cross-platform CI.

[Unreleased]: https://github.com/BizimGri/CufsmSharp/compare/v1.1.0...HEAD
[1.1.0]: https://github.com/BizimGri/CufsmSharp/compare/v1.0.0...v1.1.0
[1.0.0]: https://github.com/BizimGri/CufsmSharp/releases/tag/v1.0.0
