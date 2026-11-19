#!/usr/bin/env python3
"""Compare current MATLAB CUFSM with the historical Python and C# ports."""

from __future__ import annotations

import argparse
import csv
import json
import os
from pathlib import Path

os.environ.setdefault("MPLBACKEND", "Agg")

import matplotlib.pyplot as plt
import numpy as np


plt.rcParams["svg.hashsalt"] = "CufsmSharp MATLAB validation"

RELATIVE_TOLERANCE = 1.0e-4
ABSOLUTE_TOLERANCE = 1.0e-8


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--python", required=True, type=Path)
    parser.add_argument("--csharp", required=True, type=Path)
    parser.add_argument("--matlab", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    return parser.parse_args()


def case_map(payload: dict) -> dict[str, dict]:
    return {item["case"].upper(): item for item in payload["cases"]}


def relative_error(actual: np.ndarray, expected: np.ndarray) -> np.ndarray:
    return np.abs(actual - expected) / np.maximum(np.abs(expected), 1.0e-14)


def historical_minima(lengths: np.ndarray, values: np.ndarray) -> list[list[float]]:
    """Reproduce BucklingAnalysis.find_minimas, including shoulder minima."""
    slopes = np.diff(values) / np.diff(lengths)
    minima: list[list[float]] = []
    for index in range(slopes.size - 1):
        if slopes[index] < 0.0 < slopes[index + 1]:
            minima.append([float(lengths[index + 1]), float(values[index + 1])])

    # The historical application also labels a slope-change shoulder as a
    # minimum. This is how its axial distortional point at 12.5 in is chosen.
    for index in range(slopes.size - 2):
        if (
            slopes[index] < 0.0
            and slopes[index + 2] < 0.0
            and slopes[index + 1] < slopes[index + 2]
            and slopes[index] > slopes[index + 1]
        ):
            minima.append(
                [
                    float((lengths[index + 1] + lengths[index]) / 2.0),
                    float((values[index + 1] + values[index]) / 2.0),
                ]
            )
        elif (
            slopes[index] > 0.0
            and slopes[index + 2] > 0.0
            and slopes[index + 2] > slopes[index + 1]
            and slopes[index] > slopes[index + 1]
        ):
            minima.append(
                [
                    float((lengths[index + 2] + lengths[index + 1]) / 2.0),
                    float((values[index + 2] + values[index + 1]) / 2.0),
                ]
            )
    return minima


def compare_pair(actual_case: dict, matlab_case: dict) -> dict[str, object]:
    actual_lengths = np.asarray(actual_case["lengths_in"], dtype=float)
    matlab_lengths = np.asarray(matlab_case["lengths_in"], dtype=float)
    actual_signature = np.asarray(actual_case["signature"], dtype=float)
    matlab_signature = np.asarray(matlab_case["signature"], dtype=float)
    actual_modes = np.asarray(actual_case["all_modes"], dtype=float)
    matlab_modes = np.asarray(matlab_case["all_modes"], dtype=float)

    lengths_identical = np.array_equal(actual_lengths, matlab_lengths)
    signature_shape_identical = actual_signature.shape == matlab_signature.shape
    modes_shape_identical = actual_modes.shape == matlab_modes.shape

    if not signature_shape_identical or not modes_shape_identical:
        return {
            "lengths_identical": bool(lengths_identical),
            "signature_shape_identical": bool(signature_shape_identical),
            "all_modes_shape_identical": bool(modes_shape_identical),
            "passed": False,
        }

    signature_absolute = np.abs(actual_signature - matlab_signature)
    signature_relative = relative_error(actual_signature, matlab_signature)
    modes_absolute = np.abs(actual_modes - matlab_modes)
    modes_relative = relative_error(actual_modes, matlab_modes)
    signature_max_index = int(np.argmax(signature_relative))
    modes_max_index = tuple(int(value) for value in np.unravel_index(
        np.argmax(modes_relative), modes_relative.shape
    ))
    signature_passed = np.allclose(
        actual_signature,
        matlab_signature,
        rtol=RELATIVE_TOLERANCE,
        atol=ABSOLUTE_TOLERANCE,
    )
    modes_passed = np.allclose(
        actual_modes,
        matlab_modes,
        rtol=RELATIVE_TOLERANCE,
        atol=ABSOLUTE_TOLERANCE,
    )
    actual_minima = historical_minima(actual_lengths, actual_signature)[:2]
    matlab_minima = historical_minima(matlab_lengths, matlab_signature)[:2]
    minima_identical = bool(
        len(actual_minima) == 2
        and len(matlab_minima) == 2
        and np.allclose(
            np.asarray(actual_minima),
            np.asarray(matlab_minima),
            rtol=RELATIVE_TOLERANCE,
            atol=ABSOLUTE_TOLERANCE,
        )
    )

    return {
        "lengths_identical": bool(lengths_identical),
        "signature_shape_identical": True,
        "signature_max_absolute_error": float(np.max(signature_absolute)),
        "signature_max_relative_error": float(np.max(signature_relative)),
        "signature_max_error_half_wavelength_in": float(
            matlab_lengths[signature_max_index]
        ),
        "signature_actual_at_max_error": float(actual_signature[signature_max_index]),
        "signature_matlab_at_max_error": float(matlab_signature[signature_max_index]),
        "signature_rms_relative_error": float(np.sqrt(np.mean(signature_relative**2))),
        "signature_value_count": int(actual_signature.size),
        "signature_passed": bool(signature_passed),
        "all_modes_shape_identical": True,
        "all_modes_max_absolute_error": float(np.max(modes_absolute)),
        "all_modes_max_relative_error": float(np.max(modes_relative)),
        "all_modes_max_error_half_wavelength_in": float(
            matlab_lengths[modes_max_index[0]]
        ),
        "all_modes_max_error_mode_number": modes_max_index[1] + 1,
        "all_modes_actual_at_max_error": float(actual_modes[modes_max_index]),
        "all_modes_matlab_at_max_error": float(matlab_modes[modes_max_index]),
        "all_modes_rms_relative_error": float(np.sqrt(np.mean(modes_relative**2))),
        "all_modes_value_count": int(actual_modes.size),
        "all_modes_passed": bool(modes_passed),
        "first_two_historical_minima": actual_minima,
        "matlab_first_two_historical_minima": matlab_minima,
        "historical_minima_identical": minima_identical,
        "passed": bool(
            lengths_identical and signature_passed and modes_passed and minima_identical
        ),
    }


def plot_case(
    case_name: str,
    python_case: dict,
    csharp_case: dict,
    matlab_case: dict,
    output_path: Path,
) -> None:
    lengths = np.asarray(matlab_case["lengths_in"], dtype=float)
    matlab_values = np.asarray(matlab_case["signature"], dtype=float)
    python_values = np.asarray(python_case["signature"], dtype=float)
    csharp_values = np.asarray(csharp_case["signature"], dtype=float)

    fig, (curve_ax, error_ax) = plt.subplots(
        2,
        1,
        figsize=(12, 8),
        gridspec_kw={"height_ratios": [3, 1]},
        sharex=True,
    )
    curve_ax.plot(
        lengths,
        matlab_values,
        color="#212121",
        linewidth=3,
        label="MATLAB-compiled CUFSM v5.66 (current core)",
    )
    curve_ax.plot(lengths, python_values, color="#1565c0", linewidth=1.8, linestyle="--", label="Historical Python")
    curve_ax.plot(lengths, csharp_values, color="#ef6c00", linewidth=1.6, linestyle=":", label="CufsmSharp")
    curve_ax.set_xscale("log")
    curve_ax.set_ylabel("Load factor")
    curve_ax.set_title(f"{case_name} signature curve — MATLAB CUFSM reference")
    curve_ax.grid(True, which="both", alpha=0.3)
    curve_ax.legend()

    error_ax.plot(
        lengths,
        relative_error(python_values, matlab_values) * 1.0e6,
        color="#1565c0",
        linewidth=1.6,
        label="Python vs MATLAB",
    )
    error_ax.plot(
        lengths,
        relative_error(csharp_values, matlab_values) * 1.0e6,
        color="#ef6c00",
        linewidth=1.4,
        label="C# vs MATLAB",
    )
    error_ax.axhline(
        RELATIVE_TOLERANCE * 1.0e6,
        color="#c62828",
        linestyle="--",
        linewidth=1,
        label="0.01% tolerance",
    )
    error_ax.set_xscale("log")
    error_ax.set_xlabel("Half-wavelength [in]")
    error_ax.set_ylabel("Relative error [ppm]")
    error_ax.grid(True, which="both", alpha=0.3)
    error_ax.legend(ncol=3, fontsize=8)
    fig.tight_layout()
    fig.savefig(
        output_path.with_suffix(".png"),
        dpi=170,
        metadata={"Software": "CufsmSharp MATLAB validation"},
    )
    fig.savefig(output_path.with_suffix(".svg"), metadata={"Date": None})
    plt.close(fig)


def main() -> int:
    args = parse_args()
    output_dir = args.output.resolve()
    output_dir.mkdir(parents=True, exist_ok=True)

    python_payload = json.loads(args.python.read_text(encoding="utf-8"))
    csharp_payload = json.loads(args.csharp.read_text(encoding="utf-8-sig"))
    matlab_payload = json.loads(args.matlab.read_text(encoding="utf-8-sig"))
    python_cases = case_map(python_payload)
    csharp_cases = case_map(csharp_payload)
    matlab_cases = case_map(matlab_payload)

    summary: dict[str, object] = {
        "passed": True,
        "tolerances": {
            "relative": RELATIVE_TOLERANCE,
            "absolute": ABSOLUTE_TOLERANCE,
        },
        "matlab_provenance": matlab_payload.get("provenance", {}),
        "cases": {},
    }
    rows: list[tuple[object, ...]] = []

    for case_name in ("AXIAL", "BENDING"):
        matlab_case = matlab_cases[case_name]
        python_case = python_cases[case_name]
        csharp_case = csharp_cases[case_name]
        python_metrics = compare_pair(python_case, matlab_case)
        csharp_metrics = compare_pair(csharp_case, matlab_case)
        case_passed = bool(python_metrics["passed"] and csharp_metrics["passed"])
        summary["cases"][case_name.lower()] = {
            "passed": case_passed,
            "python_vs_matlab": python_metrics,
            "csharp_vs_matlab": csharp_metrics,
        }
        summary["passed"] = bool(summary["passed"] and case_passed)

        lengths = np.asarray(matlab_case["lengths_in"], dtype=float)
        matlab_values = np.asarray(matlab_case["signature"], dtype=float)
        python_values = np.asarray(python_case["signature"], dtype=float)
        csharp_values = np.asarray(csharp_case["signature"], dtype=float)
        for index, length in enumerate(lengths):
            rows.append(
                (
                    case_name,
                    length,
                    matlab_values[index],
                    python_values[index],
                    csharp_values[index],
                    relative_error(python_values[index : index + 1], matlab_values[index : index + 1])[0],
                    relative_error(csharp_values[index : index + 1], matlab_values[index : index + 1])[0],
                )
            )
        plot_case(
            case_name,
            python_case,
            csharp_case,
            matlab_case,
            output_dir / f"matlab_comparison_{case_name.lower()}",
        )

    (output_dir / "matlab_comparison_summary.json").write_text(
        json.dumps(summary, indent=2) + "\n", encoding="utf-8"
    )
    with (output_dir / "matlab_curve_comparison.csv").open(
        "w", newline="", encoding="utf-8"
    ) as handle:
        writer = csv.writer(handle)
        writer.writerow(
            [
                "case",
                "half_wavelength_in",
                "matlab_factor",
                "python_factor",
                "csharp_factor",
                "python_vs_matlab_relative_error",
                "csharp_vs_matlab_relative_error",
            ]
        )
        writer.writerows(rows)

    report = [
        "# MATLAB-compiled CUFSM comparison",
        "",
        f"Overall: **{'PASS' if summary['passed'] else 'FAIL'}**",
        "",
        "The official CUFSM v5.66 Apple-silicon build was compiled with MATLAB R2025b. "
        "Its `analysis/` Git tree is identical to the current checked-out CUFSM main "
        "commit recorded in the JSON summary.",
        "",
        "| Case | Comparison | Signature max relative error | First 10 modes max relative error | Historical minima | Status |",
        "|---|---|---:|---:|:---:|:---:|",
    ]
    for case_name in ("axial", "bending"):
        for label, key in (("Python vs MATLAB", "python_vs_matlab"), ("C# vs MATLAB", "csharp_vs_matlab")):
            item = summary["cases"][case_name][key]
            report.append(
                f"| {case_name.title()} | {label} | "
                f"{item.get('signature_max_relative_error', float('nan')):.3e} | "
                f"{item.get('all_modes_max_relative_error', float('nan')):.3e} | "
                f"{'same' if item.get('historical_minima_identical') else 'different'} | "
                f"{'PASS' if item['passed'] else 'FAIL'} |"
            )
    (output_dir / "matlab_comparison_report.md").write_text(
        "\n".join(report) + "\n", encoding="utf-8"
    )

    print(f"Current MATLAB comparison: {'PASS' if summary['passed'] else 'FAIL'}")
    return 0 if summary["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
