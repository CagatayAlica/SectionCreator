#!/usr/bin/env python3
"""Verify the copied pyCUFSM version and the source-code dependency chain."""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path
import re
import subprocess


FILES = (
    "__init__.py",
    "_version.py",
    "analysis.py",
    "analysis_p.py",
    "cfsm.py",
    "cutwp.py",
    "fsm.py",
    "helpers.py",
    "plotters.py",
    "preprocess.py",
    "types.py",
)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser()
    parser.add_argument("--eurocode", required=True, type=Path)
    parser.add_argument("--pycufsm", required=True, type=Path)
    parser.add_argument("--matlab", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    return parser.parse_args()


def normalise(text: str) -> str:
    text = text.replace("\r\n", "\n")
    text = text.replace("FSA.pycufsm", "pycufsm")
    # EurocodeFunctions locally changed the preferred compiled-module import;
    # both paths fall through to the same Cython/pure-Python implementations.
    text = text.replace(
        "from pycufsm import pycufsm as analysis",
        "import pycufsm.analysis_c as analysis",
    )
    text = text.replace(
        "import pycufsm.analysis_c as analysis  # pylint:disable=unused-import",
        "import pycufsm.analysis_c as analysis",
    )
    return text.rstrip() + "\n"


def digest(text: str) -> str:
    return hashlib.sha256(text.encode("utf-8")).hexdigest()


def git_show(repository: Path, spec: str) -> str:
    return subprocess.check_output(
        ["git", "show", spec], cwd=repository, text=True, stderr=subprocess.DEVNULL
    )


def git_output(repository: Path, *arguments: str) -> str:
    return subprocess.check_output(
        ["git", *arguments], cwd=repository, text=True, stderr=subprocess.DEVNULL
    ).strip()


def find_matching_commit(repository: Path, filename: str, target: str) -> str | None:
    commits = subprocess.check_output(
        ["git", "log", "--all", "--format=%H", "--", f"pycufsm/{filename}"],
        cwd=repository,
        text=True,
    ).splitlines()
    for commit in commits:
        try:
            candidate = normalise(git_show(repository, f"{commit}:pycufsm/{filename}"))
        except subprocess.CalledProcessError:
            continue
        if candidate == target:
            return commit
    return None


def main() -> int:
    args = parse_args()
    tag = "v0.1.3"
    comparisons = []
    for filename in FILES:
        copied = normalise((args.eurocode / "FSA" / "pycufsm" / filename).read_text(encoding="utf-8"))
        tagged = normalise(git_show(args.pycufsm, f"{tag}:pycufsm/{filename}"))
        matching_commit = find_matching_commit(args.pycufsm, filename, copied)
        comparisons.append(
            {
                "file": filename,
                "normalised_sha256_copied": digest(copied),
                "normalised_sha256_tag": digest(tagged),
                "identical_after_package_prefix_normalisation": copied == tagged,
                "matching_pycufsm_history_commit": matching_commit,
            }
        )

    buckling_source = (args.eurocode / "FSA" / "Program" / "BucklingAnalysis.py").read_text(encoding="utf-8")
    readme = (args.pycufsm / "README.md").read_text(encoding="utf-8")
    matlab_functions = {
        path.stem for path in (args.matlab / "analysis").glob("*.m")
    }
    expected_matlab_functions = {
        "stripmain",
        "klocal",
        "kglocal",
        "trans",
        "assemble",
        "elemprop",
        "BC_I1_5",
        "stresgen",
    }
    matlab_release_tag = "v5.66"
    matlab_release_commit = git_output(args.matlab, "rev-parse", matlab_release_tag)
    matlab_current_commit = git_output(args.matlab, "rev-parse", "HEAD")
    matlab_release_analysis_tree = git_output(
        args.matlab, "rev-parse", f"{matlab_release_tag}:analysis"
    )
    matlab_current_analysis_tree = git_output(args.matlab, "rev-parse", "HEAD:analysis")
    matlab_analysis_changes = git_output(
        args.matlab,
        "diff",
        "--name-only",
        f"{matlab_release_tag}..HEAD",
        "--",
        "analysis",
    ).splitlines()
    matlab_analysis_identical = (
        matlab_release_analysis_tree == matlab_current_analysis_tree
        and not matlab_analysis_changes
    )
    release_stripmain = git_show(
        args.matlab, f"{matlab_release_tag}:analysis/stripmain.m"
    )
    current_stripmain = git_show(args.matlab, "HEAD:analysis/stripmain.m")
    payload = {
        "passed": (
            all(item["matching_pycufsm_history_commit"] for item in comparisons)
            and "from FSA.pycufsm.fsm import strip" in buckling_source
            and "from FSA.pycufsm.preprocess import stress_gen" in buckling_source
            and bool(re.search(r"primarily a port of CUFSM", readme, re.IGNORECASE))
            and expected_matlab_functions.issubset(matlab_functions)
            and matlab_analysis_identical
        ),
        "chain": {
            "eurocode_imports_vendored_pycufsm": (
                "from FSA.pycufsm.fsm import strip" in buckling_source
                and "from FSA.pycufsm.preprocess import stress_gen" in buckling_source
            ),
            "vendored_version": (args.eurocode / "FSA" / "pycufsm" / "_version.py").read_text(encoding="utf-8").strip(),
            "comparison_tag": tag,
            "pycufsm_readme_calls_it_a_cufsm_port": bool(
                re.search(r"primarily a port of CUFSM", readme, re.IGNORECASE)
            ),
            "matlab_core_functions_present": sorted(expected_matlab_functions & matlab_functions),
            "matlab_compiled_release_vs_current": {
                "release_tag": matlab_release_tag,
                "release_commit": matlab_release_commit,
                "current_commit": matlab_current_commit,
                "release_analysis_tree": matlab_release_analysis_tree,
                "current_analysis_tree": matlab_current_analysis_tree,
                "analysis_tree_identical": matlab_analysis_identical,
                "changed_analysis_files": matlab_analysis_changes,
                "release_stripmain_sha256": digest(release_stripmain),
                "current_stripmain_sha256": digest(current_stripmain),
                "stripmain_identical": release_stripmain == current_stripmain,
                "scope_note": (
                    "The validation supplies prop/node/elem/lengths/stresses directly "
                    "to stripmain, so post-release GUI/template/preprocessor changes "
                    "are outside this numerical comparison."
                ),
            },
        },
        "copied_module_comparisons": comparisons,
    }
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")
    print(f"Provenance chain: {'PASS' if payload['passed'] else 'FAIL'}")
    for item in comparisons:
        print(
            f"{item['file']}: "
            f"{'matched ' + item['matching_pycufsm_history_commit'][:12] if item['matching_pycufsm_history_commit'] else 'no exact history match'}"
        )
    return 0 if payload["passed"] else 1


if __name__ == "__main__":
    raise SystemExit(main())
