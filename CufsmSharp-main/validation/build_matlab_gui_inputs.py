#!/usr/bin/env python3
"""Build CUFSM MAT inputs for the official compiled MATLAB component."""

from __future__ import annotations

import argparse
import json
from pathlib import Path

import numpy as np
from scipy.io import savemat


MAT_HEADER = (
    b"MATLAB 5.0 MAT-file, Platform: CufsmSharp, "
    b"Created by validation/build_matlab_gui_inputs.py"
)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--reference", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    return parser.parse_args()


def build_case(reference: dict, source_case: dict) -> dict[str, object]:
    finite_strip = reference["input"].get("finite_strip", {})
    section = reference["input"]["section"]
    # The historical BucklingAnalysis.py hard-codes these CUFSM properties;
    # they are deliberately independent of Material.E (210,000 MPa).
    elastic_modulus = float(finite_strip.get("elastic_modulus_ksi", 29_500.0))
    poisson = float(finite_strip.get("poisson_ratio", 0.3))
    shear_modulus = elastic_modulus / (2.0 * (1.0 + poisson))
    material_number = 100

    prop = np.asarray(
        [[material_number, elastic_modulus, elastic_modulus, poisson, poisson, shear_modulus]],
        dtype=float,
    )
    node = np.asarray(source_case["stressed_nodes"], dtype=float)
    node[:, 0] += 1.0
    element_count = node.shape[0] - 1
    elem = np.column_stack(
        (
            np.arange(1, element_count + 1),
            np.arange(1, element_count + 1),
            np.arange(2, element_count + 2),
            np.full(element_count, section["thickness_mm"] / 25.4),
            np.full(element_count, material_number),
        )
    ).astype(float)
    lengths = np.asarray(source_case["lengths_in"], dtype=float).reshape(-1, 1)
    m_all = np.empty((lengths.size, 1), dtype=object)
    for index in range(lengths.size):
        m_all[index, 0] = np.asarray([[1.0]])

    return {
        "prop": prop,
        "node": node,
        "elem": elem,
        "lengths": lengths,
        "springs": np.asarray([[0.0]]),
        "constraints": np.asarray([[0.0]]),
        "GBTcon": {
            "glob": np.asarray([[0.0]]),
            "dist": np.asarray([[0.0]]),
            "local": np.asarray([[0.0]]),
            "other": np.asarray([[0.0]]),
            "ospace": np.asarray([[1.0]]),
            "orth": np.asarray([[2.0]]),
            "couple": np.asarray([[1.0]]),
            "norm": np.asarray([[0.0]]),
        },
        "BC": "S-S",
        "m_all": m_all,
        "neigs": np.asarray([[10.0]]),
    }


def stabilize_mat_header(path: Path) -> None:
    """Replace SciPy's timestamped MAT v5 description with a stable header."""
    if len(MAT_HEADER) > 116:
        raise ValueError("Deterministic MAT header exceeds 116 bytes")
    with path.open("r+b") as handle:
        handle.write(MAT_HEADER.ljust(116, b" "))


def main() -> int:
    args = parse_args()
    reference = json.loads(args.reference.read_text(encoding="utf-8"))
    args.output.mkdir(parents=True, exist_ok=True)

    for source_case in reference["cases"]:
        case_name = source_case["case"].lower()
        output_path = args.output / f"matlab_input_{case_name}.mat"
        savemat(output_path, build_case(reference, source_case), do_compression=True)
        stabilize_mat_header(output_path)
        print(output_path)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
