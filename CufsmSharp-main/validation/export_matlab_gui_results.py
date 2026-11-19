#!/usr/bin/env python3
"""Convert saved compiled-CUFSM results to the common JSON schema."""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import platform
import subprocess
import xml.etree.ElementTree as ET

import numpy as np
from scipy.io import loadmat


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--reference", required=True, type=Path)
    parser.add_argument("--axial", required=True, type=Path)
    parser.add_argument("--bending", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--matlab-source", required=True, type=Path)
    parser.add_argument("--release-tag", default="v5.66")
    parser.add_argument("--installer-archive", type=Path)
    parser.add_argument("--runtime-root", type=Path)
    parser.add_argument("--component-manifest", type=Path)
    return parser.parse_args()


def sha256_file(path: Path) -> str:
    hasher = hashlib.sha256()
    with path.open("rb") as handle:
        for block in iter(lambda: handle.read(1024 * 1024), b""):
            hasher.update(block)
    return hasher.hexdigest()


def git_output(repository: Path, *arguments: str) -> str:
    return subprocess.check_output(
        ["git", *arguments], cwd=repository, text=True, stderr=subprocess.DEVNULL
    ).strip()


def read_runtime_info(runtime_root: Path | None) -> dict[str, object] | None:
    if runtime_root is None:
        return None
    version_path = runtime_root / "VersionInfo.xml"
    if not version_path.is_file():
        return None
    root = ET.parse(version_path).getroot()
    value = lambda name: (root.findtext(name) or "").strip()
    return {
        "release": value("release"),
        "description": value("description"),
        "version": value("version"),
    }


def read_component_manifest(path: Path | None) -> dict[str, object] | None:
    if path is None or not path.is_file():
        return None
    root = ET.parse(path).getroot()
    return {
        "component_name": root.attrib.get("component-name"),
        "mcr_version": ".".join(
            root.attrib.get(name, "")
            for name in ("mcr-major-version", "mcr-minor-version", "mcr-release-version")
        ),
        "need_java": root.attrib.get("need_java") == "1",
        "target_type": root.attrib.get("target_type"),
        "manifest_signature": root.attrib.get("signature"),
    }


def curve_rows(value: object) -> list[np.ndarray]:
    if isinstance(value, np.ndarray) and value.dtype == object:
        items = value.flat
    elif isinstance(value, np.ndarray) and value.ndim == 3:
        items = (value[:, :, index] for index in range(value.shape[2]))
    elif isinstance(value, (list, tuple)):
        items = iter(value)
    else:
        items = iter(np.atleast_1d(value))
    return [np.atleast_2d(np.asarray(item, dtype=float)) for item in items]


def export_case(case_name: str, mat_path: Path, reference_case: dict) -> dict[str, object]:
    raw = loadmat(mat_path, simplify_cells=True)
    if "curve" not in raw:
        raise ValueError(f"Saved CUFSM result has no curve variable: {mat_path}")
    rows = curve_rows(raw["curve"])
    expected_count = len(reference_case["lengths_in"])
    if len(rows) != expected_count:
        raise ValueError(
            f"Expected {expected_count} curve cells in {mat_path}, found {len(rows)}"
        )

    eigenvalue_count = 10
    all_modes = np.zeros((expected_count, eigenvalue_count), dtype=float)
    lengths = np.zeros(expected_count, dtype=float)
    for index, row in enumerate(rows):
        if row.shape[1] < 2:
            raise ValueError(f"Curve cell {index} does not have length/factor columns")
        if row.shape[0] < eigenvalue_count:
            raise ValueError(
                f"Curve cell {index} has only {row.shape[0]} modes; "
                f"{eigenvalue_count} are required"
            )
        mode_count = eigenvalue_count
        lengths[index] = row[0, 0]
        all_modes[index, :mode_count] = row[:mode_count, 1]

    if not np.all(np.isfinite(all_modes)) or not np.all(all_modes > 0.0):
        raise ValueError(f"Saved CUFSM modes must all be finite and positive: {mat_path}")

    reference_lengths = np.asarray(reference_case["lengths_in"], dtype=float)
    if not np.array_equal(lengths, reference_lengths):
        raise ValueError(f"Saved CUFSM lengths do not match the reference: {mat_path}")

    return {
        "case": case_name,
        "lengths_in": lengths.tolist(),
        "lengths_mm": (lengths * 25.4).tolist(),
        "signature": all_modes[:, 0].tolist(),
        "all_modes": all_modes.tolist(),
        "stressed_nodes": reference_case["stressed_nodes"],
    }


def main() -> int:
    args = parse_args()
    reference = json.loads(args.reference.read_text(encoding="utf-8"))
    reference_cases = {item["case"].upper(): item for item in reference["cases"]}
    cases = [
        export_case("AXIAL", args.axial, reference_cases["AXIAL"]),
        export_case("BENDING", args.bending, reference_cases["BENDING"]),
    ]
    matlab_source = args.matlab_source.resolve()
    release_commit = git_output(matlab_source, "rev-parse", args.release_tag)
    current_commit = git_output(matlab_source, "rev-parse", "HEAD")
    release_analysis_tree = git_output(
        matlab_source, "rev-parse", f"{args.release_tag}:analysis"
    )
    current_analysis_tree = git_output(matlab_source, "rev-parse", "HEAD:analysis")
    changed_analysis_files = git_output(
        matlab_source,
        "diff",
        "--name-only",
        f"{args.release_tag}..HEAD",
        "--",
        "analysis",
    ).splitlines()
    core_analysis_changed = bool(
        changed_analysis_files or release_analysis_tree != current_analysis_tree
    )
    if core_analysis_changed:
        raise ValueError(
            f"{args.release_tag} analysis/ no longer matches current HEAD; "
            "a compiled current-MATLAB result is required"
        )

    raw_files = {
        "axial": {
            "name": args.axial.name,
            "sha256": sha256_file(args.axial),
        },
        "bending": {
            "name": args.bending.name,
            "sha256": sha256_file(args.bending),
        },
    }
    installer = None
    if args.installer_archive:
        installer = {
            "name": args.installer_archive.name,
            "sha256": sha256_file(args.installer_archive),
        }
    runtime_info = read_runtime_info(args.runtime_root)
    component_manifest = read_component_manifest(args.component_manifest)
    payload = {
        "provenance": {
            "source_repository": "https://github.com/thinwalled/cufsm-git",
            "source_release": args.release_tag,
            "source_release_url": (
                "https://github.com/thinwalled/cufsm-git/releases/tag/"
                f"{args.release_tag}"
            ),
            "source_commit": release_commit,
            "matlab_version": "R2025b compiled standalone",
            "solver": "stripmain.m",
            "execution_method": (
                "mclFeval(stripmain) against the extracted official compiled component"
            ),
            "execution_host": {
                "system": platform.system(),
                "architecture": platform.machine(),
            },
            "execution_runtime": runtime_info,
            "compiled_component": component_manifest,
            "current_main_commit": current_commit,
            "release_analysis_tree": release_analysis_tree,
            "current_analysis_tree": current_analysis_tree,
            "changed_analysis_files_since_release": changed_analysis_files,
            "core_analysis_changed_since_release": core_analysis_changed,
            "raw_result_files": raw_files,
            "installer_archive": installer,
        },
        "input": reference["input"],
        "cases": cases,
    }
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")
    print(args.output)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
