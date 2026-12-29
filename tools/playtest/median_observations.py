"""Read-only deterministic median summary CLI for Raveldis P1.2 RC2 observation CSV files."""
from __future__ import annotations

import json
import math
from pathlib import Path
import statistics
import sys
from typing import Any, Sequence

if __package__:
    from .validate_observations import (
        Diagnostic,
        EXPECTED_HEADERS,
        SECONDS_COLUMNS,
        _CliArgumentError,
        _SilentArgumentParser,
        validate_and_load,
    )
else:
    from validate_observations import (
        Diagnostic,
        EXPECTED_HEADERS,
        SECONDS_COLUMNS,
        _CliArgumentError,
        _SilentArgumentParser,
        validate_and_load,
    )


def normalize_zero(value: float) -> float:
    """Normalize -0.0 to +0.0 without altering other finite numbers."""
    return 0.0 if value == 0.0 else float(value)


def compute_median(values: Sequence[float]) -> float | None:
    """Compute a finite nonnegative median using statistics.median.

    Returns None for an empty sequence.
    Raises ValueError if any input value or the computed median is non-finite or negative.
    """
    if not values:
        return None

    normalized: list[float] = []
    for raw in values:
        val = float(raw)
        if not math.isfinite(val):
            raise ValueError("non_finite_value")
        if val < 0.0:
            raise ValueError("negative_value")
        normalized.append(normalize_zero(val))

    med = float(statistics.median(normalized))
    if not math.isfinite(med):
        raise ValueError("non_finite_result")
    if med < 0.0:
        raise ValueError("negative_result")
    return normalize_zero(med)


def summarize_file(path: str | Path) -> tuple[int, list[Diagnostic], dict[str, Any] | None]:
    """Validate an observation CSV via validate_observations and compute column medians.

    Returns (exit_code, diagnostics, summary_or_none).
      0 = valid
      1 = data, schema, or non-finite calculation error
      2 = I/O error
    """
    exit_code, diagnostics, valid_rows, _ = validate_and_load(path)
    if exit_code != 0:
        return exit_code, diagnostics, None

    columns: dict[str, dict[str, Any]] = {}
    calc_diagnostics: list[Diagnostic] = []

    for col_idx, col_name in SECONDS_COLUMNS:
        samples: list[float] = []
        for row in valid_rows:
            text = row[col_idx].strip()
            if text == "":
                continue
            val = float(text)
            if not math.isfinite(val) or val < 0.0:
                calc_diagnostics.append(Diagnostic(None, col_name, "non_finite_result"))
                samples = []
                break
            samples.append(normalize_zero(val))

        if any(d.column == col_name for d in calc_diagnostics):
            continue

        try:
            med = compute_median(samples)
        except ValueError:
            calc_diagnostics.append(Diagnostic(None, col_name, "non_finite_result"))
            continue

        columns[col_name] = {
            "median": med,
            "samples": len(samples),
        }

    if calc_diagnostics:
        return 1, calc_diagnostics, None

    summary: dict[str, Any] = {
        "observations": len(valid_rows),
        "columns": columns,
    }
    return 0, [], summary


def format_summary_json(summary: dict[str, Any]) -> str:
    """Serialize summary to deterministic ASCII JSON rejecting NaN/Infinity."""
    return json.dumps(summary, sort_keys=True, allow_nan=False, ensure_ascii=True, indent=2)


def _parse_args(argv: Sequence[str] | None) -> str:
    parser = _SilentArgumentParser(
        prog="median_observations.py",
        description="Compute deterministic medians for a validated Raveldis P1.2 RC2 observation CSV.",
    )
    parser.add_argument("csv_path", help="Path to the observation CSV file.")
    namespace = parser.parse_args(argv)
    if not isinstance(namespace.csv_path, str) or not namespace.csv_path:
        raise _CliArgumentError()
    return namespace.csv_path


def main(argv: Sequence[str] | None = None) -> int:
    try:
        csv_path = _parse_args(argv)
    except _CliArgumentError:
        print("argument_error", file=sys.stderr)
        return 2
    except SystemExit as exc:
        code = exc.code if isinstance(exc.code, int) else 2
        return 0 if code == 0 else 2

    exit_code, diagnostics, summary = summarize_file(csv_path)
    if exit_code == 0 and summary is not None:
        print(format_summary_json(summary))
        return 0

    for item in diagnostics:
        print(item.format(), file=sys.stderr)
    return exit_code


__all__ = [
    "EXPECTED_HEADERS",
    "SECONDS_COLUMNS",
    "compute_median",
    "format_summary_json",
    "main",
    "normalize_zero",
    "summarize_file",
]


if __name__ == "__main__":
    raise SystemExit(main())
