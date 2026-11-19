#!/usr/bin/env python3
"""Export the untouched EurocodeFunctions_V05 Main.py analysis as validation data.

The script imports the repository passed with --source, runs the same C-section,
material, lengths, stress generation, and finite-strip solver as Main.py, then
writes machine-readable data and non-interactive copies of both plots.
"""

from __future__ import annotations

import argparse
import csv
import json
import os
from pathlib import Path
import subprocess
import sys
import tempfile
from types import SimpleNamespace

os.environ.setdefault("MPLBACKEND", "Agg")
sys.dont_write_bytecode = True

import matplotlib.pyplot as plt
import numpy as np


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--source", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    return parser.parse_args()


def git_commit(path: Path) -> str:
    return subprocess.check_output(
        ["git", "rev-parse", "HEAD"], cwd=path, text=True
    ).strip()


def serialise(value):
    if isinstance(value, np.ndarray):
        return value.tolist()
    if isinstance(value, np.generic):
        return value.item()
    raise TypeError(f"Cannot serialise {type(value)!r}")


def plot_case(result: dict, section, output: Path) -> None:
    case = result["case"]
    lengths = np.asarray(result["lengths_in"])
    factors = np.asarray(result["signature"])
    minima = result["minima"]

    fig, (curve_ax, section_ax) = plt.subplots(1, 2, figsize=(15, 8))
    curve_ax.plot(lengths, factors, color="#1565c0", linewidth=2)
    curve_ax.set_xscale("log")
    curve_ax.set_ylim(bottom=0)
    curve_ax.grid(True, which="both", alpha=0.35)
    curve_ax.set_title("SIGNATURE CURVE")
    curve_ax.set_xlabel("Half-wavelength [in]")
    curve_ax.set_ylabel("Load Factor - Pcr / Py" if case == "AXIAL" else "Load Factor - Mcr / My")

    for index, minimum in enumerate(minima[:2], start=1):
        x_value, y_value = minimum
        curve_ax.scatter([x_value], [y_value], color="#c62828", zorder=3)
        curve_ax.annotate(
            f"Mode {index}: {x_value * 25.4:.2f} mm, {y_value:.6f}",
            (x_value, y_value),
            xytext=(8, -18 if index == 1 else 10),
            textcoords="offset points",
            fontsize=9,
            bbox={"boxstyle": "round,pad=0.35", "facecolor": "#fff59d", "alpha": 0.8},
        )

    section_ax.plot(section.nodes[:, 1], section.nodes[:, 2], color="#263238", linewidth=2)
    section_ax.axis("equal")
    section_ax.grid(True, alpha=0.35)
    section_ax.set_title("SECTION")
    section_ax.set_xlabel("[mm]")
    section_ax.set_ylabel("[mm]")

    loading = "Pure compression" if case == "AXIAL" else "Compression on top fibre"
    fig.suptitle(
        f"Python reference — {section.descp_Plot}\n{case}, {loading}",
        fontsize=12,
    )
    fig.tight_layout(rect=[0, 0, 1, 0.94])
    fig.savefig(output.with_suffix(".png"), dpi=160)
    fig.savefig(output.with_suffix(".svg"))
    plt.close(fig)


def main() -> int:
    args = parse_args()
    source = args.source.resolve()
    output = args.output.resolve()
    output.mkdir(parents=True, exist_ok=True)
    sys.path.insert(0, str(source))

    from Section.Materials import material
    from Section.CreateSections import C_Section
    from FSA.Program.BucklingAnalysis import Buckling
    from FSA.pycufsm._version import __version__ as vendored_pycufsm_version

    steel = material("S350", 350, 420)
    section = C_Section(140, 45, 10, 1.2, 2.5, 270, steel)
    unit = SimpleNamespace(unit="METRIC")

    cases = []
    with tempfile.TemporaryDirectory(prefix="cufsm-python-reference-") as temp_dir:
        previous = Path.cwd()
        os.chdir(temp_dir)
        try:
            for case in ("AXIAL", "BENDING"):
                analysis = Buckling(steel, section, case, unit)
                raw = analysis.runAnalysis()
                minima, maxima = analysis.find_minimas(raw["X_values"], raw["Y_values"])
                minima_list = [np.asarray(point, dtype=float).tolist() for point in minima]
                maxima_list = [np.asarray(point, dtype=float).tolist() for point in maxima]
                critical = []
                for index, mode_name in enumerate(("local", "distortional")):
                    if index < len(minima_list):
                        factor = float(minima_list[index][1])
                        critical.append(
                            {
                                "mode": mode_name,
                                "half_wavelength_in": float(minima_list[index][0]),
                                "half_wavelength_mm": float(minima_list[index][0] * 25.4),
                                "load_factor": factor,
                                "critical_stress_mpa": factor * steel.fy,
                            }
                        )

                result = {
                    "case": case,
                    "lengths_in": raw["X_values"],
                    "lengths_mm": raw["X_values"] * 25.4,
                    "signature": raw["Y_values"],
                    "all_modes": raw["Y_values_allmodes"],
                    "minima": minima_list,
                    "maxima": maxima_list,
                    "critical_modes": critical,
                    "stressed_nodes": raw["Orig_coords"],
                }
                cases.append(result)
        finally:
            os.chdir(previous)

    payload = {
        "provenance": {
            "source_repository": "https://github.com/CagatayAlica/EurocodeFunctions_V05",
            "source_commit": git_commit(source),
            "source_branch": "V02",
            "vendored_pycufsm_version": vendored_pycufsm_version,
            "numpy_version": np.__version__,
        },
        "input": {
            "units": "mm, MPa",
            "material": {
                "name": steel.name,
                "fy_mpa": steel.fy,
                "fu_mpa": steel.fu,
                "e_mpa": steel.E,
                "poisson": steel.v,
            },
            # BucklingAnalysis.py intentionally does not use steel.E here.
            # Its finite-strip call defines an independent CUFSM material row
            # with E=29,500 ksi and nu=0.3; keep that distinction explicit so
            # MATLAB/C# reproductions cannot silently solve a different model.
            "finite_strip": {
                "elastic_modulus_ksi": 29500.0,
                "poisson_ratio": 0.3,
                "shear_modulus_ksi": 29500.0 / (2.0 * (1.0 + 0.3)),
                "boundary_condition": "S-S",
                "longitudinal_terms_per_length": [1],
                "eigenvalue_count": 10,
                "half_wavelength_unit": "in",
            },
            "section": {
                "type": "lipped C",
                "web_mm": section.A,
                "flange_mm": section.B,
                "lip_mm": section.C,
                "thickness_mm": section.t,
                "inside_radius_mm": section.R,
                "rotation_deg": section.angle,
            },
        },
        "section_properties": {
            "area_mm2": section.Ar,
            "centroid_x_mm": section.zgx,
            "centroid_y_mm": section.zgy,
            "ix_mm4": section.Ix,
            "iy_mm4": section.Iy,
            "ixy_mm4": section.Ixy,
            "wx_mm3": section.Wx,
            "wy_mm3": section.Wy,
            "torsion_j_mm4": section.It,
            "warping_cw_mm6": section.Cw,
            "shear_center_x_mm": section.xsc,
            "shear_center_y_mm": section.ysc,
            "xo_mm": section.xo,
        },
        "section_nodes_mm": [[float(row[1]), float(row[2])] for row in section.nodes],
        "cases": cases,
    }

    json_path = output / "python_reference.json"
    json_path.write_text(
        json.dumps(payload, default=serialise, indent=2, allow_nan=False) + "\n",
        encoding="utf-8",
    )

    for result in cases:
        slug = result["case"].lower()
        with (output / f"python_{slug}.csv").open("w", newline="", encoding="utf-8") as handle:
            writer = csv.writer(handle)
            writer.writerow(["half_wavelength_in", "half_wavelength_mm", "load_factor"])
            writer.writerows(
                zip(result["lengths_in"], result["lengths_mm"], result["signature"])
            )
        plot_case(result, section, output / f"python_{slug}")

    print(json_path)
    for result in cases:
        for mode in result["critical_modes"]:
            print(
                f"{result['case']} {mode['mode']}: "
                f"L={mode['half_wavelength_mm']:.3f} mm, "
                f"factor={mode['load_factor']:.12g}, "
                f"stress={mode['critical_stress_mpa']:.6f} MPa"
            )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
