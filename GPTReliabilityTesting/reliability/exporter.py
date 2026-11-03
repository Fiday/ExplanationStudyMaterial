"""Export text fields to incident_session folders without losing participant rows."""
from __future__ import annotations
import argparse
import re
from collections import Counter, defaultdict
from pathlib import Path
from typing import Any
from .common import read_csv, write_csv

COLUMNS = ("output_input", "output_instructions", "output_reasoning")
REQUIRED = {"source_file", "incidentId", "run_index", *COLUMNS}
MANIFEST_FIELDS = ["csv_record_number", "source_file", "source_row_index", "prompt_id", "incidentId", "sessionId", "csv_run_index", "file_index_written", "status", "predicted_type", "column", "output_path"]


def extract_session_id(source_file: str, session_regex: str | None = None) -> str:
    # Windows source paths must also work when analyzing the CSV on Linux/macOS.
    name = source_file.replace("\\", "/").rsplit("/", 1)[-1]
    pattern = session_regex or r"(?:^|[_\-.])(s\d+)(?=[_\-.]|$)"
    regex = re.compile(pattern, flags=re.IGNORECASE)
    if regex.groups < 1:
        raise ValueError("Session regex must include a capture group")
    matches = list(regex.finditer(name))
    if len(matches) != 1 or not matches[0].group(1):
        raise ValueError(f"Cannot identify exactly one session ID in source_file={source_file!r}. Use --session-regex with one capture group.")
    return matches[0].group(1).lower()


def safe_component(text: str, label: str) -> str:
    if not text or not re.fullmatch(r"[A-Za-z0-9_-]+", text):
        raise ValueError(f"Unsafe or empty {label} {text!r}. Use letters, numbers, underscores or hyphens.")
    return text


def build_plan(rows: list[dict[str, str]], output_dir: Path, index_mode: str = "original",
               only_ok: bool = False, session_regex: str | None = None) -> list[dict[str, Any]]:
    plan = []
    seen = {}
    counters: dict[str, int] = defaultdict(int)
    for record_number, row in enumerate(rows, 2):
        if only_ok and row.get("status", "").lower() != "ok":
            continue
        incident = safe_component(row.get("incidentId", "").strip(), "incident ID")
        session = safe_component(extract_session_id(row.get("source_file", ""), session_regex), "session ID")
        folder = f"{incident}_{session}"
        counters[folder] += 1
        if index_mode == "sequential-within-folder":
            index = str(counters[folder])
        elif index_mode == "original":
            index = row.get("run_index", "").strip()
            if not re.fullmatch(r"[1-9][0-9]*", index):
                raise ValueError(f"CSV record {record_number}: run_index must be a positive integer; got {index!r}")
        else:
            raise ValueError("Unknown index mode")
        for column in COLUMNS:
            relative = Path(folder) / column / f"{index}.txt"
            key = str(relative).casefold()
            if key in seen:
                raise ValueError(
                    f"Path collision between CSV records {seen[key]} and {record_number}: {relative}. "
                    "Different participants can share incident/session/run_index. Use --index-mode sequential-within-folder to preserve every row. --overwrite never allows two CSV records to overwrite each other."
                )
            seen[key] = record_number
            plan.append({
                "csv_record_number": record_number, "source_file": row.get("source_file", ""),
                "source_row_index": row.get("source_row_index", ""), "prompt_id": row.get("prompt_id", ""),
                "incidentId": row["incidentId"], "sessionId": session, "csv_run_index": row.get("run_index", ""),
                "file_index_written": index, "status": row.get("status", ""), "predicted_type": row.get("predicted_type", ""),
                "column": column, "output_path": relative.as_posix(), "text": row.get(column, ""),
            })
    # Reject traversal via pre-existing symlinks, including symlinked field directories.
    root = output_dir.resolve()
    for item in plan:
        target = (output_dir / item["output_path"]).resolve()
        if root not in target.parents:
            raise ValueError(f"Output path escapes root (possibly through a symlink): {target}")
    return plan


def convert(input_csv: Path, output_dir: Path, index_mode: str = "original", only_ok: bool = False,
            overwrite: bool = False, dry_run: bool = False, session_regex: str | None = None,
            write_manifest: bool = True) -> list[dict[str, Any]]:
    rows, fields = read_csv(input_csv)
    if not REQUIRED.issubset(fields):
        raise ValueError(f"Missing CSV columns: {sorted(REQUIRED - set(fields))}")
    if only_ok and "status" not in fields:
        raise ValueError("--only-ok requires a status column")
    plan = build_plan(rows, output_dir, index_mode, only_ok, session_regex)
    paths = [output_dir / item["output_path"] for item in plan]
    if write_manifest:
        paths.append(output_dir / "manifest.csv")
    # Preflight every path before writing anything, not halfway through conversion.
    for path in paths:
        if path.exists() and (not overwrite or not path.is_file()):
            raise FileExistsError(f"Output exists: {path}. Use a fresh directory or --overwrite to explicitly replace planned files.")
        parent = path.parent
        while parent != output_dir.parent and parent != parent.parent:
            if parent.exists() and not parent.is_dir():
                raise FileExistsError(f"A regular file blocks the output directory: {parent}")
            if parent == output_dir:
                break
            parent = parent.parent
    print(f"CSV rows: {len(rows)}; rows selected: {len(plan) // 3}; text files: {len(plan)}; mode: {index_mode}")
    print(f"Output root: {output_dir}")
    print("Session distribution: " + str(dict(Counter(item['sessionId'] for item in plan if item['column'] == 'output_input'))))
    if dry_run:
        for item in plan[:12]:
            print(f"  {item['source_file']} run={item['csv_run_index']} -> {item['output_path']}")
        print("Dry run only; no files written.")
        return plan
    for item in plan:
        path = output_dir / item["output_path"]
        path.parent.mkdir(parents=True, exist_ok=True)
        # Preserve field contents, including embedded newlines; do not add a newline.
        with path.open("w" if overwrite else "x", encoding="utf-8", newline="") as handle:
            handle.write(item["text"])
    if write_manifest:
        write_csv(output_dir / "manifest.csv", plan, MANIFEST_FIELDS)
        print(f"Manifest: {output_dir / 'manifest.csv'}")
    return plan


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Export raw_runs.csv into incidentId_s2/output_input|output_instructions|output_reasoning/index.txt")
    parser.add_argument("--input", required=True, type=Path)
    parser.add_argument("--output", default=Path("output"), type=Path)
    parser.add_argument("--index-mode", choices=["original", "sequential-within-folder"], default="original")
    parser.add_argument("--session-regex")
    parser.add_argument("--only-ok", action="store_true")
    parser.add_argument("--overwrite", action="store_true")
    parser.add_argument("--no-manifest", action="store_true")
    parser.add_argument("--dry-run", action="store_true")
    args = parser.parse_args(argv)
    convert(args.input, args.output, args.index_mode, args.only_ok, args.overwrite, args.dry_run, args.session_regex, not args.no_manifest)
    return 0
