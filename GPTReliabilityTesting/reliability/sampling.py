"""Input discovery and seeded sampling without replacement."""
from __future__ import annotations
import glob
import os
import random
import sys
from collections import defaultdict
from pathlib import Path
from typing import Any
from .common import digest, normalize_type, read_csv

SELECTED_FIELDS = ["selection_order", "prompt_id", "global_row_index", "source_file", "source_file_index", "source_row_index", "incidentId", "original_type", "prompt_chars", "prompt_sha256", "userPrompt"]


def resolve_input_files(inputs: list[str], file_pattern: str, recursive: bool = True) -> list[Path]:
    candidates: list[Path] = []
    for text in inputs:
        path = Path(text)
        if any(symbol in text for symbol in "*?["):
            matches = [Path(name) for name in glob.glob(text, recursive=recursive)]
            if not matches:
                raise FileNotFoundError(f"Input pattern matched no files: {text}")
            candidates.extend(item for item in matches if item.is_file())
        elif path.is_file():
            candidates.append(path)
        elif path.is_dir():
            candidates.extend(path.rglob(file_pattern) if recursive else path.glob(file_pattern))
        else:
            raise FileNotFoundError(f"Input path does not exist: {path}")
    unique = {os.path.normcase(str(path.resolve())): path for path in candidates if path.is_file() and path.suffix.lower() == ".csv"}
    paths = sorted(unique.values(), key=lambda item: str(item).casefold())
    if not paths:
        raise ValueError(f"No CSV files found (folder pattern {file_pattern!r}). Add your study files to inputs/expl.")
    return paths


def load_prompts(files: list[Path]) -> list[dict[str, Any]]:
    prompts: list[dict[str, Any]] = []
    for file_index, path in enumerate(files, 1):
        rows, fields = read_csv(path)
        mapping = {key.lower(): key for key in fields}
        for required in ("userprompt", "incidentid"):
            if required not in mapping:
                raise ValueError(f"{path}: required column {required!r} missing. Found: {fields}")
        if not rows:
            print(f"WARNING: empty CSV: {path}", file=sys.stderr)
        for source_row, row in enumerate(rows, 1):
            prompt = row[mapping["userprompt"]]
            if not prompt.strip():
                raise ValueError(f"{path}, data row {source_row}: userPrompt is empty.")
            original = normalize_type(row.get(mapping.get("type", ""), ""))
            prompts.append({
                "global_row_index": len(prompts) + 1,
                "source_file": str(path), "source_file_index": file_index,
                "source_row_index": source_row,
                "prompt_id": f"file{file_index}_row{source_row}",
                "incidentId": row[mapping["incidentid"]],
                "original_type": original,
                "userPrompt": prompt, "prompt_chars": len(prompt),
                "prompt_sha256": digest(prompt),
            })
    if not prompts:
        raise ValueError("No nonempty input files.")
    return prompts


def select_prompts(rows: list[dict[str, Any]], m: int, seed: int = 42,
                   sampling_mode: str = "file", selection: str = "random",
                   balance_original_type: bool = False, only_original_type: str = "") -> list[dict[str, Any]]:
    if m < 0:
        raise ValueError("m must be nonnegative (0 means all eligible rows).")
    if balance_original_type and (only_original_type or selection == "first"):
        raise ValueError("Balanced selection cannot be combined with --only-original-type or --selection first.")
    eligible = [row for row in rows if not only_original_type or row["original_type"] == only_original_type]
    if not eligible:
        raise ValueError("No prompts match the requested original type.")
    if m > len(eligible):
        print(f"WARNING: requested {m} prompts; only {len(eligible)} are eligible. Selecting all eligible rows.", file=sys.stderr)
    count = min(m or len(eligible), len(eligible))
    rng = random.Random(seed)

    def sample(pool: list[dict[str, Any]], number: int) -> list[dict[str, Any]]:
        if selection == "first":
            return list(pool[:number])
        if sampling_mode == "row":
            return rng.sample(pool, min(number, len(pool)))
        if sampling_mode != "file":
            raise ValueError("sampling_mode must be file or row")
        by_file: dict[str, list[dict[str, Any]]] = defaultdict(list)
        for item in pool:
            by_file[item["source_file"]].append(item)
        for group in by_file.values():
            rng.shuffle(group)
        chosen: list[dict[str, Any]] = []
        while by_file and len(chosen) < number:
            name = rng.choice(list(by_file))
            chosen.append(by_file[name].pop())
            if not by_file[name]:
                del by_file[name]
        return chosen

    if balance_original_type:
        audio = [row for row in eligible if row["original_type"] == "Audio"]
        text = [row for row in eligible if row["original_type"] == "Text"]
        chosen = sample(audio, (count + 1) // 2) + sample(text, count // 2)
        chosen_ids = {id(row) for row in chosen}
        if len(chosen) < count:
            print("WARNING: insufficient rows for exact balance; backfilling from remaining eligible rows.", file=sys.stderr)
            chosen += sample([row for row in eligible if id(row) not in chosen_ids], count - len(chosen))
        rng.shuffle(chosen)
    else:
        chosen = sample(eligible, count)
    return [dict(row, selection_order=index) for index, row in enumerate(chosen, 1)]


def load_selection(path: Path) -> list[dict[str, Any]]:
    rows, fields = read_csv(path)
    required = {"source_file", "source_row_index", "incidentId", "userPrompt", "original_type", "prompt_id"}
    if not required.issubset(fields):
        raise ValueError("Selection file must be from project v4 and include full userPrompt text. Older selection files contain only lengths.")
    if not rows:
        raise ValueError("Selection file is empty.")
    ids = set()
    for index, row in enumerate(rows, 1):
        if not row["userPrompt"].strip() or row["prompt_id"] in ids:
            raise ValueError("Empty prompt or duplicate prompt ID in selection file.")
        ids.add(row["prompt_id"])
        actual = digest(row["userPrompt"])
        if row.get("prompt_sha256") and row["prompt_sha256"] != actual:
            raise ValueError(f"Prompt hash mismatch in selection row {index}.")
        row.update(selection_order=index, original_type=normalize_type(row["original_type"]), prompt_sha256=actual, prompt_chars=len(row["userPrompt"]))
    return rows
