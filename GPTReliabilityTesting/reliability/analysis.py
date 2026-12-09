"""Offline descriptive statistics. Repeatability is distinct from original agreement."""
from __future__ import annotations
import argparse
import math
from collections import defaultdict
from datetime import datetime, timezone
from pathlib import Path
from typing import Any
from .common import normalize_type, read_csv, write_csv, write_json

SUMMARY_FIELDS = [
    "selection_order", "prompt_id", "global_row_index", "source_file", "source_file_index", "source_row_index", "incidentId",
    "planned_n", "attempted_n", "not_attempted_n", "ok_n", "error_n", "original_type", "audio_count", "text_count",
    "audio_rate", "text_rate", "majority_type", "is_tie", "majority_rate", "pairwise_agreement",
    "binary_entropy_bits", "entropy_base", "match_original_rate", "agreement_with_original_rate",
    "original_decision_repeated_rate", "majority_matches_original", "decision_warning_n",
]


def ratio(numerator: float, denominator: float) -> float | None:
    return numerator / denominator if denominator else None


def average(values: list[float | None]) -> float | None:
    valid = [value for value in values if value is not None]
    return sum(valid) / len(valid) if valid else None


def entropy_binary(audio: int, text: int) -> float | None:
    total = audio + text
    if not total:
        return None
    return -sum((count / total) * math.log2(count / total) for count in (audio, text) if count) + 0.0


def pairwise_agreement(audio: int, text: int) -> float | None:
    total = audio + text
    return ratio(audio * (audio - 1) + text * (text - 1), total * (total - 1)) if total >= 2 else None


def prompt_key(row: dict[str, Any]) -> tuple[str, str, str]:
    # Incident alone or source row alone is NOT unique across participants.
    return (str(row.get("source_file", "")), str(row.get("source_row_index", "")), str(row.get("incidentId", "")))


def summarize(rows: list[dict[str, Any]], selected: list[dict[str, Any]] | None = None,
              planned_n: int | None = None) -> tuple[list[dict[str, Any]], dict[str, Any]]:
    groups: dict[tuple[str, str, str], list[dict[str, Any]]] = defaultdict(list)
    metadata: dict[tuple[str, str, str], dict[str, Any]] = {}
    seen_runs = set()
    for row in selected or []:
        key = prompt_key(row)
        if key in metadata:
            raise ValueError(f"Duplicate prompt identity in selection: {key}")
        groups[key] = []
        metadata[key] = row
    for row in rows:
        key = prompt_key(row)
        run_id = (key, str(row.get("run_index", "")))
        if run_id in seen_runs:
            raise ValueError(f"Duplicate prompt/run combination {run_id}. Analyze separate experiments separately.")
        seen_runs.add(run_id)
        groups[key].append(row)
        metadata.setdefault(key, row)

    run_matrix = {original: {predicted: 0 for predicted in ("Audio", "Text")} for original in ("Audio", "Text")}
    majority_matrix = {original: {prediction: 0 for prediction in ("Audio", "Text", "Tie", "NoValidRuns")} for original in ("Audio", "Text")}
    summaries = []
    valid_unknown_original = 0
    for key, runs in groups.items():
        meta = metadata[key]
        originals = {normalize_type(row.get("original_type", "")) for row in [meta] + runs}
        originals.discard("")
        if len(originals) > 1:
            raise ValueError(f"Conflicting original decisions for prompt {key}")
        original = next(iter(originals), "")
        valid = [row for row in runs if str(row.get("status", "")).lower() == "ok" and normalize_type(row.get("predicted_type"))]
        audio = sum(normalize_type(row["predicted_type"]) == "Audio" for row in valid)
        text = len(valid) - audio
        total = len(valid)
        majority = "NoValidRuns" if not total else ("Tie" if audio == text else ("Audio" if audio > text else "Text"))
        agreement = ratio(audio if original == "Audio" else text, total) if original else None
        majority_match = int(majority == original) if original and majority in ("Audio", "Text") else None
        for row in valid:
            if original:
                run_matrix[original][normalize_type(row["predicted_type"]) ] += 1
            else:
                valid_unknown_original += 1
        if original:
            majority_matrix[original][majority] += 1
        item = {field: meta.get(field, "") for field in SUMMARY_FIELDS[:7]}
        item.update({
            "planned_n": planned_n, "attempted_n": len(runs),
            "not_attempted_n": max(planned_n - len(runs), 0) if planned_n is not None else None,
            "ok_n": total, "error_n": len(runs) - total, "original_type": original,
            "audio_count": audio, "text_count": text, "audio_rate": ratio(audio, total), "text_rate": ratio(text, total),
            "majority_type": majority, "is_tie": int(majority == "Tie"),
            "majority_rate": ratio(max(audio, text), total),
            "pairwise_agreement": pairwise_agreement(audio, text),
            "binary_entropy_bits": entropy_binary(audio, text), "entropy_base": 2,
            "match_original_rate": agreement, "agreement_with_original_rate": agreement,
            "original_decision_repeated_rate": agreement, "majority_matches_original": majority_match,
            "decision_warning_n": sum(bool(row.get("decision_warning")) for row in valid),
        })
        summaries.append(item)
    total_audio = sum(row["audio_count"] for row in summaries)
    total_text = sum(row["text_count"] for row in summaries)
    total_ok = total_audio + total_text
    known_audio = sum(run_matrix["Audio"].values())
    known_text = sum(run_matrix["Text"].values())
    known_total = known_audio + known_text
    agreed = run_matrix["Audio"]["Audio"] + run_matrix["Text"]["Text"]
    majority_denominator = sum(majority_matrix[o][p] for o in ("Audio", "Text") for p in ("Audio", "Text"))
    majority_agreed = majority_matrix["Audio"]["Audio"] + majority_matrix["Text"]["Text"]
    known_ties = sum(majority_matrix[o]["Tie"] for o in ("Audio", "Text"))
    overall = {
        "created_at_utc": datetime.now(timezone.utc).isoformat(),
        "m_prompts": len(summaries), "n_per_prompt": planned_n,
        "total_planned_calls": len(summaries) * planned_n if planned_n is not None else None,
        "total_completed_attempts": len(rows), "total_ok_calls": total_ok, "total_error_calls": len(rows) - total_ok,
        "total_not_attempted_calls": sum(row["not_attempted_n"] for row in summaries) if planned_n is not None else None,
        "valid_runs_unknown_original": valid_unknown_original,
        "overall_audio_rate": ratio(total_audio, total_ok),
        "overall_agreement_with_original_rate": ratio(agreed, known_total),
        "original_audio_to_repeated_audio_rate": ratio(run_matrix["Audio"]["Audio"], known_audio),
        "original_text_to_repeated_text_rate": ratio(run_matrix["Text"]["Text"], known_text),
        "original_audio_runs_total": known_audio, "original_text_runs_total": known_text,
        "original_audio_predicted_audio_count": run_matrix["Audio"]["Audio"],
        "original_text_predicted_text_count": run_matrix["Text"]["Text"],
        "agreement_denominator_valid_known_original_runs": known_total,
        "macro_mean_agreement_with_original_rate": average([row["agreement_with_original_rate"] for row in summaries]),
        "macro_original_audio_to_repeated_audio_rate": average([row["agreement_with_original_rate"] for row in summaries if row["original_type"] == "Audio"]),
        "macro_original_text_to_repeated_text_rate": average([row["agreement_with_original_rate"] for row in summaries if row["original_type"] == "Text"]),
        "majority_agreement_excluding_ties_rate": ratio(majority_agreed, majority_denominator),
        "majority_agreement_counting_ties_as_nonagreement_rate": ratio(majority_agreed, majority_denominator + known_ties),
        "majority_agreement_denominator_non_tied_known_prompts": majority_denominator,
        "tied_prompt_count": sum(row["is_tie"] for row in summaries),
        "prompts_with_no_valid_runs": sum(row["ok_n"] == 0 for row in summaries),
        "run_level_confusion_matrix": run_matrix, "majority_type_confusion_matrix": majority_matrix,
        "mean_majority_rate": average([row["majority_rate"] for row in summaries]),
        "mean_pairwise_agreement": average([row["pairwise_agreement"] for row in summaries]),
        "mean_binary_entropy_bits": average([row["binary_entropy_bits"] for row in summaries]),
        "entropy_unit": "bits", "entropy_log_base": 2,
        "notes": [
            "Original decisions are study reference decisions, not independently verified ground truth.",
            "Run-level rates weight each valid run equally; macro rates weight each eligible prompt equally.",
            "Failures are counted separately and excluded from Audio/Text denominators.",
            "Ties are not assigned to Audio or Text. Missing/undefined statistics are null in JSON and empty in CSV.",
            "Pairwise agreement is undefined below two valid repeats; entropy is undefined with zero valid repeats.",
            "These are descriptive statistics; repeated runs within prompts and prompts within participants are clustered.",
        ],
    }
    return summaries, overall


def write_reports(output_dir: Path, summaries: list[dict[str, Any]], overall: dict[str, Any]) -> None:
    output_dir.mkdir(parents=True, exist_ok=True)
    write_csv(output_dir / "per_prompt_summary.csv", summaries, SUMMARY_FIELDS)
    write_csv(output_dir / "per_prompt_majority_vs_original.csv", summaries, SUMMARY_FIELDS)
    run = overall["run_level_confusion_matrix"]
    majority = overall["majority_type_confusion_matrix"]
    write_csv(output_dir / "run_level_confusion_matrix.csv", [
        {"original_type": o, "repeated_type": p, "count": run[o][p]} for o in run for p in run[o]
    ], ["original_type", "repeated_type", "count"])
    write_csv(output_dir / "majority_type_confusion_matrix.csv", [
        {"original_type": o, "majority_repeated_type": p, "prompt_count": majority[o][p]} for o in majority for p in majority[o]
    ], ["original_type", "majority_repeated_type", "prompt_count"])
    # Additional wide matrices are convenient for directly reading rows x columns.
    write_csv(output_dir / "run_level_confusion_matrix_wide.csv", [dict(original_type=o, **run[o]) for o in run], ["original_type", "Audio", "Text"])
    write_csv(output_dir / "majority_type_confusion_matrix_wide.csv", [dict(original_type=o, **majority[o]) for o in majority], ["original_type", "Audio", "Text", "Tie", "NoValidRuns"])
    write_json(output_dir / "overall_summary.json", overall)
    write_json(output_dir / "decision_agreement_summary.json", overall)


def print_summary(overall: dict[str, Any]) -> None:
    def percent(value: Any) -> str:
        return "N/A" if value is None else f"{value:.2%}"
    print(f"Prompts: {overall['m_prompts']}; valid runs: {overall['total_ok_calls']}; failures: {overall['total_error_calls']}")
    print("Agreement with original: " + percent(overall["overall_agreement_with_original_rate"]))
    print("Original Audio -> repeated Audio: " + percent(overall["original_audio_to_repeated_audio_rate"]))
    print("Original Text -> repeated Text: " + percent(overall["original_text_to_repeated_text_rate"]))
    print(f"Tied prompts: {overall['tied_prompt_count']}; entropy: base 2 (bits)")


def analyze_file(path: Path, output_dir: Path, planned_n: int | None = None) -> dict[str, Any]:
    rows, fields = read_csv(path)
    required = {"source_file", "source_row_index", "incidentId", "run_index", "status", "predicted_type", "original_type"}
    if not required.issubset(fields):
        raise ValueError(f"Missing raw-results columns: {sorted(required - set(fields))}")
    summaries, overall = summarize(rows, planned_n=planned_n)
    overall["input_raw_runs"] = str(path)
    write_reports(output_dir, summaries, overall)
    print_summary(overall)
    print(f"Reports written to: {output_dir}")
    return overall


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Recalculate agreement and repeatability without API calls.")
    parser.add_argument("--input", type=Path, help="Raw-results CSV; defaults to OUTPUT_DIR/raw_runs.csv")
    parser.add_argument("--output-dir", type=Path, default=Path("analysis_results"))
    parser.add_argument("--planned-n", type=int, help="Known planned repeats per prompt; not inferred from successful rows.")
    args = parser.parse_args(argv)
    if args.planned_n is not None and args.planned_n <= 0:
        parser.error("--planned-n must be positive")
    analyze_file(args.input or args.output_dir / "raw_runs.csv", args.output_dir, args.planned_n)
    return 0
