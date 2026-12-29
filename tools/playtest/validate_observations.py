"""Read-only privacy-safe validator for Raveldis P1.2 RC2 playtest observation CSV files."""
from __future__ import annotations

import argparse
import csv
from dataclasses import dataclass
from decimal import Decimal, InvalidOperation
import math
from pathlib import Path
import re
import sys
from typing import Sequence

EXPECTED_HEADERS: tuple[str, ...] = (
    "id",
    "build",
    "platform",
    "input",
    "tujuan_pertama",
    "detik_tujuan",
    "jalur_pertama",
    "detik_sampai_seberang",
    "jatuh_tidak_sengaja",
    "jalur_kembali",
    "kamera_terhalang",
    "paham_pemulihan",
    "bantuan",
    "hambatan",
    "ucapan_singkat",
    "tujuan_spontan",
)

ID_COLUMN_INDEX = 0
SECONDS_COLUMNS: tuple[tuple[int, str], ...] = (
    (5, "detik_tujuan"),
    (7, "detik_sampai_seberang"),
)

_DECIMAL_DOT_RE = re.compile(r"^[+-]?(?:[0-9]+(?:\.[0-9]*)?|\.[0-9]+)$")


@dataclass(frozen=True)
class Diagnostic:
    line: int | None
    column: str | None
    code: str

    def format(self) -> str:
        if self.line is None:
            return self.code
        if self.column is None:
            return f"line {self.line}: {self.code}"
        return f"line {self.line} {self.column}: {self.code}"


class _CliArgumentError(Exception):
    pass


class _SilentArgumentParser(argparse.ArgumentParser):
    def error(self, message: str) -> None:
        raise _CliArgumentError()


def is_valid_optional_seconds(raw: str) -> bool:
    """Validate optional nonnegative finite dot-decimal seconds; accepts -0.0."""
    text = raw.strip()
    if text == "":
        return True
    if "," in text or "_" in text:
        return False
    if _DECIMAL_DOT_RE.fullmatch(text) is None:
        return False
    try:
        dec = Decimal(text)
    except InvalidOperation:
        return False
    if not dec.is_finite() or dec < 0:
        return False
    try:
        flt = float(text)
    except (OverflowError, ValueError):
        return False
    return math.isfinite(flt) and flt >= 0.0


def validate_and_load(path: str | Path) -> tuple[int, list[Diagnostic], list[list[str]], int]:
    """Validate a playtest observation CSV file and return validated rows without echoing input.

    Returns (exit_code, diagnostics, valid_rows, data_row_count).
      0 = valid
      1 = data or schema error
      2 = I/O error
    """
    diagnostics: list[Diagnostic] = []
    valid_rows: list[list[str]] = []
    data_rows = 0

    try:
        stream = open(path, mode="rb")
    except FileNotFoundError:
        return 2, [Diagnostic(None, None, "io_not_found")], [], 0
    except IsADirectoryError:
        return 2, [Diagnostic(None, None, "io_is_directory")], [], 0
    except PermissionError:
        return 2, [Diagnostic(None, None, "io_permission_denied")], [], 0
    except (OSError, ValueError):
        return 2, [Diagnostic(None, None, "io_error")], [], 0

    current_decode_line = 0

    def _iter_utf8_lines():
        nonlocal current_decode_line
        first = True
        for raw_line in stream:
            current_decode_line += 1
            if first:
                first = False
                if raw_line.startswith(b"\xef\xbb\xbf"):
                    raw_line = raw_line[3:]
            yield raw_line.decode("utf-8")

    try:
        with stream:
            reader = csv.reader(_iter_utf8_lines(), dialect="excel", strict=True)
            header: list[str] | None = None
            header_line = 1

            while True:
                start_line = reader.line_num + 1
                try:
                    row = next(reader)
                except StopIteration:
                    break
                except UnicodeDecodeError:
                    diagnostics.append(Diagnostic(current_decode_line or start_line, None, "invalid_utf8"))
                    return 1, diagnostics, [], data_rows
                except csv.Error:
                    diagnostics.append(Diagnostic(start_line, None, "csv_malformed"))
                    return 1, diagnostics, [], data_rows
                except OSError:
                    return 2, [Diagnostic(None, None, "io_error")], [], 0

                if not row:
                    continue

                header = row
                header_line = start_line
                break

            if header is None:
                diagnostics.append(Diagnostic(1, None, "header_missing"))
                return 1, diagnostics, [], 0

            if len(header) != len(EXPECTED_HEADERS):
                diagnostics.append(Diagnostic(header_line, None, "header_width_mismatch"))
                return 1, diagnostics, [], 0

            for idx, expected_name in enumerate(EXPECTED_HEADERS):
                if header[idx] != expected_name:
                    diagnostics.append(Diagnostic(header_line, expected_name, "header_mismatch"))

            if diagnostics:
                return 1, diagnostics, [], 0

            seen_ids: set[str] = set()

            while True:
                start_line = reader.line_num + 1
                try:
                    row = next(reader)
                except StopIteration:
                    break
                except UnicodeDecodeError:
                    diagnostics.append(Diagnostic(current_decode_line or start_line, None, "invalid_utf8"))
                    return 1, diagnostics, [], data_rows
                except csv.Error:
                    diagnostics.append(Diagnostic(start_line, None, "csv_malformed"))
                    return 1, diagnostics, [], data_rows
                except OSError:
                    return 2, [Diagnostic(None, None, "io_error")], [], 0

                if not row:
                    continue

                data_rows += 1
                row_has_error = False

                if len(row) != len(EXPECTED_HEADERS):
                    diagnostics.append(Diagnostic(start_line, None, "row_width_mismatch"))
                    continue

                normalized_id = row[ID_COLUMN_INDEX].strip().casefold()
                if not normalized_id:
                    diagnostics.append(Diagnostic(start_line, "id", "id_empty"))
                    row_has_error = True
                elif normalized_id in seen_ids:
                    diagnostics.append(Diagnostic(start_line, "id", "id_duplicate"))
                    row_has_error = True
                else:
                    seen_ids.add(normalized_id)

                for col_idx, col_name in SECONDS_COLUMNS:
                    if not is_valid_optional_seconds(row[col_idx]):
                        diagnostics.append(Diagnostic(start_line, col_name, "invalid_seconds"))
                        row_has_error = True

                if not row_has_error:
                    valid_rows.append(row)
    except OSError:
        return 2, [Diagnostic(None, None, "io_error")], [], 0

    if diagnostics:
        return 1, diagnostics, [], data_rows
    return 0, [], valid_rows, data_rows


def validate_file(path: str | Path) -> tuple[int, list[Diagnostic], int]:
    """Validate a playtest observation CSV file without echoing untrusted input.

    Returns (exit_code, diagnostics, data_row_count).
      0 = valid
      1 = data or schema error
      2 = I/O error
    """
    exit_code, diagnostics, _, data_rows = validate_and_load(path)
    return exit_code, diagnostics, data_rows


def _parse_args(argv: Sequence[str] | None) -> str:
    parser = _SilentArgumentParser(
        prog="validate_observations.py",
        description="Validate a Raveldis P1.2 RC2 playtest observation CSV (read-only).",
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

    exit_code, diagnostics, data_rows = validate_file(csv_path)
    if exit_code == 0:
        print(f"OK rows={data_rows}")
        return 0

    for item in diagnostics:
        print(item.format(), file=sys.stderr)
    return exit_code


if __name__ == "__main__":
    raise SystemExit(main())
