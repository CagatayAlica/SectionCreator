#!/usr/bin/env python3
"""Compare the Python reference export with the standalone C# result."""

from __future__ import annotations

import argparse
import csv
import json
import math
import os
from pathlib import Path

os.environ.setdefault("MPLBACKEND", "Agg")

import matplotlib.pyplot as plt
import numpy as np


SIGNATURE_RTOL = 1.0e-4
SIGNATURE_ATOL = 1.0e-9
ALL_MODES_RTOL = 1.0e-4
ALL_MODES_ATOL = 1.0e-8
SECTION_RTOL = 1.0e-10
SECTION_ATOL = 1.0e-8
NODE_ATOL = 1.0e-11
STRESS_RTOL = 1.0e-10
STRESS_ATOL = 1.0e-10


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--reference", required=True, type=Path)
    parser.add_argument("--candidate", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    return parser.parse_args()


def relative_error(actual: np.ndarray, expected: np.ndarray) -> np.ndarray:
    scale = np.maximum(np.abs(expected), 1.0e-14)
    return np.abs(actual - expected) / scale


def case_map(payload: dict) -> dict[str, dict]:
    return {item["case"]: item for item in payload["cases"]}


def stressed_nodes(case: dict) -> np.ndarray:
    nodes = case["stressed_nodes"]
    if nodes and isinstance(nodes[0], dict):
        return np.asarray(
            [[node["id"], node["x_in"], node["y_in"], node["stress_ksi"]] for node in nodes],
            dtype=float,
        )
    return np.asarray([[node[0], node[1], node[2], node[7]] for node in nodes], dtype=float)


def plot_comparison(case_name: str, reference: dict, candidate: dict, output: Path) -> None:
    lengths = np.asarray(reference["lengths_in"], dtype=float)
    expected = np.asarray(reference["signature"], dtype=float)
    actual = np.asarray(candidate["signature"], dtype=float)
    rel_ppm = relative_error(actual, expected) * 1.0e6

    fig, (curve_ax, error_ax) = plt.subplots(
        2, 1, figsize=(12, 8), gridspec_kw={"height_ratios": [3, 1]}, sharex=True
    )
    curve_ax.plot(lengths, expected, color="#1565c0", linewidth=3, label="Python / pyCUFSM 0.1.3")
    curve_ax.plot(
        lengths,
        actual,
        color="#ef6c00",
        linestyle="--",
        linewidth=1.8,
        label="Independent C#",
    )
    curve_ax.set_xscale("log")
    curve_ax.set_ylabel("Load factor")
    curve_ax.grid(True, which="both", alpha=0.3)
    curve_ax.legend()
    curve_ax.set_title(f"{case_name} signature curve comparison")

    error_ax.plot(lengths, rel_ppm, color="#6a1b9a", linewidth=1.8)
    error_ax.axhline(SIGNATURE_RTOL * 1.0e6, color="#c62828", linestyle=":", label="tolerance")
    error_ax.set_xscale("log")
    error_ax.set_xlabel("Half-wavelength [in]")
    error_ax.set_ylabel("Relative error [ppm]")
    error_ax.grid(True, which="both", alpha=0.3)
    error_ax.legend()
    fig.tight_layout()
    fig.savefig(output.with_suffix(".png"), dpi=170)
    fig.savefig(output.with_suffix(".svg"))
    plt.close(fig)


def main() -> int:
    args = parse_args()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    reference = json.loads(args.reference.read_text(encoding="utf-8"))
    candidate = json.loads(args.candidate.read_text(encoding="utf-8-sig"))
    reference_cases = case_map(reference)
    candidate_cases = case_map(candidate)
    failures: list[str] = []
    metrics: dict[str, object] = {}

    reference_finite_strip = reference["input"]["finite_strip"]
    candidate_finite_strip = candidate["input"]["finite_strip"]
    finite_strip_keys = (
        "elastic_modulus_ksi",
        "poisson_ratio",
        "shear_modulus_ksi",
        "boundary_condition",
        "longitudinal_terms_per_length",
        "eigenvalue_count",
        "half_wavelength_unit",
    )
    finite_strip_mismatches = [
        key
        for key in finite_strip_keys
        if candidate_finite_strip.get(key) != reference_finite_strip.get(key)
    ]
    finite_strip_passed = not finite_strip_mismatches
    metrics["finite_strip_definition"] = {
        "checked_fields": list(finite_strip_keys),
        "mismatches": finite_strip_mismatches,
        "passed": finite_strip_passed,
    }
    if not finite_strip_passed:
        failures.append("finite-strip definition")

    reference_properties = reference["section_properties"]
    candidate_properties = candidate["section_properties"]
    section_rows = []
    for key, expected_value in reference_properties.items():
        actual_value = candidate_properties[key]
        absolute = abs(actual_value - expected_value)
        relative = absolute / max(abs(expected_value), 1.0e-14)
        passed = math.isclose(actual_value, expected_value, rel_tol=SECTION_RTOL, abs_tol=SECTION_ATOL)
        section_rows.append((key, expected_value, actual_value, absolute, relative, passed))
        if not passed:
            failures.append(f"section property {key}")
    significant_section_relative_errors = [
        row[4] for row in section_rows if abs(row[1]) > 1.0e-6
    ]
    metrics["section_properties"] = {
        "count": len(section_rows),
        "max_absolute_error": max(row[3] for row in section_rows),
        "max_relative_error": max(significant_section_relative_errors),
        "max_relative_error_including_near_zero_ixy": max(row[4] for row in section_rows),
        "passed": all(row[5] for row in section_rows),
    }

    reference_nodes = np.asarray(reference["section_nodes_mm"], dtype=float)
    candidate_nodes = np.asarray(candidate["section_nodes_mm"], dtype=float)
    node_error = np.abs(candidate_nodes - reference_nodes)
    nodes_passed = reference_nodes.shape == candidate_nodes.shape and np.all(node_error <= NODE_ATOL)
    metrics["section_nodes"] = {
        "shape": list(reference_nodes.shape),
        "max_absolute_error_mm": float(np.max(node_error)),
        "tolerance_mm": NODE_ATOL,
        "passed": bool(nodes_passed),
    }
    if not nodes_passed:
        failures.append("section nodes")

    curve_rows = []
    for case_name in ("AXIAL", "BENDING"):
        expected_case = reference_cases[case_name]
        actual_case = candidate_cases[case_name]
        expected_lengths = np.asarray(expected_case["lengths_in"], dtype=float)
        actual_lengths = np.asarray(actual_case["lengths_in"], dtype=float)
        lengths_passed = np.array_equal(expected_lengths, actual_lengths)
        if not lengths_passed:
            failures.append(f"{case_name} lengths")

        expected_signature = np.asarray(expected_case["signature"], dtype=float)
        actual_signature = np.asarray(actual_case["signature"], dtype=float)
        signature_absolute = np.abs(actual_signature - expected_signature)
        signature_relative = relative_error(actual_signature, expected_signature)
        signature_passed = np.allclose(
            actual_signature,
            expected_signature,
            rtol=SIGNATURE_RTOL,
            atol=SIGNATURE_ATOL,
        )
        if not signature_passed:
            failures.append(f"{case_name} signature")

        expected_modes = np.asarray(expected_case["all_modes"], dtype=float)
        actual_modes = np.asarray(actual_case["all_modes"], dtype=float)
        modes_absolute = np.abs(actual_modes - expected_modes)
        modes_relative = relative_error(actual_modes, expected_modes)
        modes_passed = expected_modes.shape == actual_modes.shape and np.allclose(
            actual_modes,
            expected_modes,
            rtol=ALL_MODES_RTOL,
            atol=ALL_MODES_ATOL,
        )
        if not modes_passed:
            failures.append(f"{case_name} first 10 modes")

        expected_stress = stressed_nodes(expected_case)
        actual_stress = stressed_nodes(actual_case)
        stress_absolute = np.abs(actual_stress - expected_stress)
        stress_relative = relative_error(actual_stress, expected_stress)
        stress_passed = expected_stress.shape == actual_stress.shape and np.allclose(
            actual_stress,
            expected_stress,
            rtol=STRESS_RTOL,
            atol=STRESS_ATOL,
        )
        if not stress_passed:
            failures.append(f"{case_name} stressed nodes")

        expected_critical = expected_case["critical_modes"]
        actual_critical = actual_case["critical_modes"]
        critical_passed = len(expected_critical) == len(actual_critical)
        if critical_passed:
            for expected_mode, actual_mode in zip(expected_critical, actual_critical):
                critical_passed &= expected_mode["mode"] == actual_mode["mode"]
                critical_passed &= math.isclose(
                    expected_mode["half_wavelength_in"],
                    actual_mode["half_wavelength_in"],
                    rel_tol=0,
                    abs_tol=1e-12,
                )
                critical_passed &= math.isclose(
                    expected_mode["load_factor"],
                    actual_mode["load_factor"],
                    rel_tol=SIGNATURE_RTOL,
                    abs_tol=SIGNATURE_ATOL,
                )
        if not critical_passed:
            failures.append(f"{case_name} critical modes")

        metrics[case_name.lower()] = {
            "points": int(expected_signature.size),
            "lengths_identical": bool(lengths_passed),
            "signature_max_absolute_error": float(np.max(signature_absolute)),
            "signature_max_relative_error": float(np.max(signature_relative)),
            "signature_rms_relative_error": float(np.sqrt(np.mean(signature_relative**2))),
            "signature_passed": bool(signature_passed),
            "all_modes_values": int(expected_modes.size),
            "all_modes_max_absolute_error": float(np.max(modes_absolute)),
            "all_modes_max_relative_error": float(np.max(modes_relative)),
            "all_modes_passed": bool(modes_passed),
            "stressed_nodes_max_absolute_error": float(np.max(stress_absolute)),
            "stressed_nodes_max_relative_error": float(np.max(stress_relative)),
            "stressed_nodes_passed": bool(stress_passed),
            "critical_modes_passed": bool(critical_passed),
        }

        for index, length in enumerate(expected_lengths):
            curve_rows.append(
                (
                    case_name,
                    length,
                    expected_signature[index],
                    actual_signature[index],
                    signature_absolute[index],
                    signature_relative[index],
                )
            )
        plot_comparison(case_name, expected_case, actual_case, output / f"comparison_{case_name.lower()}")

    passed = not failures
    summary = {
        "passed": passed,
        "tolerances": {
            "signature_relative": SIGNATURE_RTOL,
            "signature_absolute": SIGNATURE_ATOL,
            "all_modes_relative": ALL_MODES_RTOL,
            "all_modes_absolute": ALL_MODES_ATOL,
            "section_relative": SECTION_RTOL,
            "section_absolute": SECTION_ATOL,
            "node_absolute_mm": NODE_ATOL,
            "stress_relative": STRESS_RTOL,
            "stress_absolute": STRESS_ATOL,
        },
        "failures": failures,
        "metrics": metrics,
    }
    (output / "comparison_summary.json").write_text(
        json.dumps(summary, indent=2) + "\n", encoding="utf-8"
    )

    with (output / "curve_point_comparison.csv").open("w", newline="", encoding="utf-8") as handle:
        writer = csv.writer(handle)
        writer.writerow(
            ["case", "half_wavelength_in", "python_factor", "csharp_factor", "absolute_error", "relative_error"]
        )
        writer.writerows(curve_rows)

    with (output / "section_property_comparison.csv").open("w", newline="", encoding="utf-8") as handle:
        writer = csv.writer(handle)
        writer.writerow(["property", "python", "csharp", "absolute_error", "relative_error", "passed"])
        writer.writerows(section_rows)

    report = [
        "# Automated comparison result",
        "",
        f"Overall: **{'PASS' if passed else 'FAIL'}**",
        "",
        "| Check | Count | Maximum relative error | Status |",
        "|---|---:|---:|:---:|",
        f"| Finite-strip definition | {len(finite_strip_keys)} | exact metadata match | {'PASS' if finite_strip_passed else 'FAIL'} |",
        f"| Section properties | {metrics['section_properties']['count']} | {metrics['section_properties']['max_relative_error']:.3e} | {'PASS' if metrics['section_properties']['passed'] else 'FAIL'} |",
    ]
    for case_name in ("axial", "bending"):
        item = metrics[case_name]
        report.append(
            f"| {case_name.title()} signature | {item['points']} | {item['signature_max_relative_error']:.3e} | {'PASS' if item['signature_passed'] else 'FAIL'} |"
        )
        report.append(
            f"| {case_name.title()} first 10 modes | {item['all_modes_values']} | {item['all_modes_max_relative_error']:.3e} | {'PASS' if item['all_modes_passed'] else 'FAIL'} |"
        )
        report.append(
            f"| {case_name.title()} stressed nodes | 47 | {item['stressed_nodes_max_relative_error']:.3e} | {'PASS' if item['stressed_nodes_passed'] else 'FAIL'} |"
        )
    if failures:
        report.extend(["", "Failures: " + ", ".join(failures)])
    (output / "comparison_report.md").write_text("\n".join(report) + "\n", encoding="utf-8")

    print(f"Comparison: {'PASS' if passed else 'FAIL'}")
    for case_name in ("axial", "bending"):
        item = metrics[case_name]
        print(
            f"{case_name}: max signature relative error={item['signature_max_relative_error']:.3e}; "
            f"max first-10 relative error={item['all_modes_max_relative_error']:.3e}"
        )
    return 0 if passed else 1


if __name__ == "__main__":
    raise SystemExit(main())
