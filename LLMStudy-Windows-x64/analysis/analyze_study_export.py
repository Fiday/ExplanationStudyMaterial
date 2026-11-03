#!/usr/bin/env python3
"""
Analyze exported ratings from the LLM Pairwise Web Study (v1.3+).

Primary research questions
--------------------------
1. Detail:
   When the original trial participant requested "more", "less", or "keep"
   detail, do independent human raters judge the later-session response as
   moving in that direction?

2. Empathy:
   Same question for empathy.

3. Plausibility:
   How logical/plausible is the later-session output after raters see the
   incident context, matching previous-session feedback, generated output,
   and the LLM's stated reasoning?

4. Data quality:
   Which questionnaire participants passed the instructed-response attention
   checks, and how sensitive are the substantive results to excluding those
   who did not?

The script deliberately produces BOTH:
- results using all substantive ratings, and
- results using attention-qualified raters.

This avoids silently dropping participants.

Install
-------
    python -m pip install pandas numpy scipy statsmodels matplotlib

Run
---
    python analyze_study_export.py study_export.csv --output-dir analysis

Example with stricter attention filtering:
    python analyze_study_export.py study_export.csv ^
        --output-dir analysis ^
        --min-attention-checks 2 ^
        --attention-pass-threshold 0.80 ^
        --bootstrap-reps 2000

Important interpretation
------------------------
detail_later_minus_earlier and empathy_later_minus_earlier:
    -3 ... -1 : earlier session judged higher
     0        : tie
    +1 ... +3 : later session judged higher

Original feedback:
    more -> positive score is expected
    less -> negative score is expected
    keep -> score near zero is expected

For "keep", this script reports:
- strict alignment: exactly 0
- tolerant alignment: absolute score <= --keep-tolerance (default 1)

Attention checks are never included as substantive observations.
"""

from __future__ import annotations

import argparse
import json
import math
import sys
import warnings
from dataclasses import dataclass
from pathlib import Path
from typing import Callable, Iterable

import numpy as np
import pandas as pd


APP_ANALYSIS_VERSION = "1.0.0"

REQUIRED_COLUMNS = {
    "participant_id",
    "pair_id",
    "trial_number",
    "transition",
    "is_attention_check",
    "include_in_substantive_analysis",
    "attention_check_passed",
    "detail_later_minus_earlier",
    "empathy_later_minus_earlier",
    "plausibility_later",
    "original_review_match_status",
    "original_level_of_detail",
    "original_level_of_empathy",
    "original_frequency_of_use",
}

OPTIONAL_COLUMNS = {
    "trial_completion_status",
    "participant_completed_at",
    "comparison_elapsed_seconds",
    "reasoning_elapsed_seconds",
    "source_participant_id",
    "from_session",
    "to_session",
    "event_criticality_label",
    "traffic_density_label",
    "road_type_label",
    "left_is_later",
}


@dataclass
class QCConfig:
    min_attention_checks: int
    attention_pass_threshold: float
    keep_tolerance: int


def normalize_feedback(value: object) -> str:
    text = str(value).strip().lower()
    if text in {"more", "less", "keep"}:
        return text
    if text in {"", "nan", "none", "na", "n/a"}:
        return ""
    return text


def to_numeric(series: pd.Series) -> pd.Series:
    return pd.to_numeric(series, errors="coerce")


def to_boolish(series: pd.Series) -> pd.Series:
    text = series.astype(str).str.strip().str.lower()
    return text.isin({"1", "true", "yes", "y"})


def validate_columns(df: pd.DataFrame) -> None:
    missing = sorted(REQUIRED_COLUMNS - set(df.columns))
    if missing:
        raise ValueError(
            "The export CSV is missing required columns:\n  - "
            + "\n  - ".join(missing)
            + "\n\nExport the current study data from the admin dashboard."
        )


def read_export(path: Path) -> pd.DataFrame:
    df = pd.read_csv(path, low_memory=False)
    validate_columns(df)

    # Normalize types.
    for col in (
        "detail_later_minus_earlier",
        "empathy_later_minus_earlier",
        "plausibility_later",
        "trial_number",
        "comparison_elapsed_seconds",
        "reasoning_elapsed_seconds",
    ):
        if col in df.columns:
            df[col] = to_numeric(df[col])

    for col in ("is_attention_check", "include_in_substantive_analysis"):
        df[col] = to_boolish(df[col])

    df["attention_check_passed_num"] = to_numeric(df["attention_check_passed"])

    for col in ("original_level_of_detail", "original_level_of_empathy"):
        df[col] = df[col].map(normalize_feedback)

    for col in (
        "participant_id",
        "pair_id",
        "transition",
        "original_review_match_status",
        "original_frequency_of_use",
    ):
        df[col] = df[col].fillna("").astype(str).str.strip()

    return df


def participant_quality(df: pd.DataFrame, cfg: QCConfig) -> pd.DataFrame:
    participants = sorted(df["participant_id"].dropna().astype(str).unique())
    rows: list[dict[str, object]] = []

    for participant_id in participants:
        p = df[df["participant_id"].astype(str) == participant_id]
        checks = p[p["is_attention_check"]].copy()
        completed_checks = checks["attention_check_passed_num"].notna()
        completed = checks.loc[completed_checks]
        n_checks = len(completed)
        n_passed = int((completed["attention_check_passed_num"] == 1).sum())
        pass_rate = n_passed / n_checks if n_checks else np.nan

        substantive = p[p["include_in_substantive_analysis"]].copy()
        n_part1 = int(substantive[
            ["detail_later_minus_earlier", "empathy_later_minus_earlier"]
        ].notna().all(axis=1).sum())
        n_plausibility = int(substantive["plausibility_later"].notna().sum())

        if n_checks < cfg.min_attention_checks:
            qc_status = "insufficient_checks"
            attention_qualified = False
        elif pass_rate >= cfg.attention_pass_threshold:
            qc_status = "pass"
            attention_qualified = True
        else:
            qc_status = "fail"
            attention_qualified = False

        target = np.nan
        if "comparisons_target" in p.columns:
            target_values = to_numeric(p["comparisons_target"]).dropna()
            if len(target_values):
                target = int(target_values.iloc[0])

        questionnaire_complete = False
        if "participant_completed_at" in p.columns:
            questionnaire_complete = (
                p["participant_completed_at"]
                .fillna("")
                .astype(str)
                .str.strip()
                .ne("")
                .any()
            )
        elif not math.isnan(target):
            questionnaire_complete = (
                n_part1 >= target and n_plausibility >= target
            )

        rows.append(
            {
                "participant_id": participant_id,
                "attention_checks_completed": n_checks,
                "attention_checks_passed": n_passed,
                "attention_pass_rate": round(pass_rate, 6)
                if not np.isnan(pass_rate)
                else np.nan,
                "attention_qc_status": qc_status,
                "attention_qualified": int(attention_qualified),
                "substantive_comparisons_completed": n_part1,
                "plausibility_reviews_completed": n_plausibility,
                "comparisons_target": target,
                "questionnaire_complete": int(questionnaire_complete),
                "paper_primary": int(attention_qualified and pd.notna(target) and target > 0
                                     and n_part1 >= target and n_plausibility >= target),
                "median_comparison_seconds": (
                    round(
                        float(
                            pd.to_numeric(
                                substantive.get(
                                    "comparison_elapsed_seconds",
                                    pd.Series(dtype=float),
                                ),
                                errors="coerce",
                            ).median()
                        ),
                        3,
                    )
                    if "comparison_elapsed_seconds" in substantive.columns
                    and substantive["comparison_elapsed_seconds"].notna().any()
                    else np.nan
                ),
                "median_reasoning_seconds": (
                    round(
                        float(
                            pd.to_numeric(
                                substantive.get(
                                    "reasoning_elapsed_seconds",
                                    pd.Series(dtype=float),
                                ),
                                errors="coerce",
                            ).median()
                        ),
                        3,
                    )
                    if "reasoning_elapsed_seconds" in substantive.columns
                    and substantive["reasoning_elapsed_seconds"].notna().any()
                    else np.nan
                ),
            }
        )

    return pd.DataFrame(rows)


def cluster_bootstrap_ci(
    data: pd.DataFrame,
    value_fn: Callable[[pd.DataFrame], np.ndarray],
    reps: int,
    seed: int,
    alpha: float = 0.05,
) -> tuple[float, float]:
    """
    Participant-cluster bootstrap.

    Entire raters are resampled rather than individual rows. This preserves
    within-rater dependence when estimating descriptive confidence intervals.
    """
    if data.empty or reps <= 0:
        return np.nan, np.nan

    groups = {
        pid: group.copy()
        for pid, group in data.groupby("participant_id", sort=False)
    }
    participant_ids = list(groups)
    if not participant_ids:
        return np.nan, np.nan

    rng = np.random.default_rng(seed)
    stats = np.empty(reps, dtype=float)
    stats[:] = np.nan

    for i in range(reps):
        sampled_ids = rng.choice(
            participant_ids,
            size=len(participant_ids),
            replace=True,
        )
        values: list[np.ndarray] = []
        for pid in sampled_ids:
            arr = np.asarray(value_fn(groups[pid]), dtype=float)
            arr = arr[np.isfinite(arr)]
            if arr.size:
                values.append(arr)

        if values:
            combined = np.concatenate(values)
            stats[i] = float(np.mean(combined))

    valid = stats[np.isfinite(stats)]
    if valid.size < max(20, reps // 10):
        return np.nan, np.nan

    return (
        float(np.quantile(valid, alpha / 2)),
        float(np.quantile(valid, 1 - alpha / 2)),
    )


def descriptive_group_summary(
    df: pd.DataFrame,
    outcome: str,
    feedback_col: str,
    reps: int,
    seed: int,
) -> pd.DataFrame:
    rows: list[dict[str, object]] = []
    group_cols = ["transition", feedback_col]

    working = df[df[outcome].notna()].copy()
    working = working[working[feedback_col].isin(["less", "keep", "more"])]

    for keys, group in working.groupby(group_cols, dropna=False):
        transition, feedback = keys
        values = group[outcome].astype(float)
        ci_low, ci_high = cluster_bootstrap_ci(
            group,
            value_fn=lambda g, c=outcome: g[c].to_numpy(dtype=float),
            reps=reps,
            seed=seed + len(rows) * 37,
        )

        rows.append(
            {
                "transition": transition,
                "feedback": feedback,
                "n_ratings": len(group),
                "n_raters": group["participant_id"].nunique(),
                "n_pairs": group["pair_id"].nunique(),
                "mean": round(float(values.mean()), 6),
                "participant_cluster_bootstrap_ci_low": round(ci_low, 6)
                if np.isfinite(ci_low)
                else np.nan,
                "participant_cluster_bootstrap_ci_high": round(ci_high, 6)
                if np.isfinite(ci_high)
                else np.nan,
                "sd": round(float(values.std(ddof=1)), 6)
                if len(values) > 1
                else np.nan,
                "median": round(float(values.median()), 6),
                "q25": round(float(values.quantile(0.25)), 6),
                "q75": round(float(values.quantile(0.75)), 6),
                "earlier_higher_rate": round(float((values < 0).mean()), 6),
                "tie_rate": round(float((values == 0).mean()), 6),
                "later_higher_rate": round(float((values > 0).mean()), 6),
            }
        )

    # Add overall transition rows.
    for transition, group in working.groupby("transition"):
        values = group[outcome].astype(float)
        ci_low, ci_high = cluster_bootstrap_ci(
            group,
            value_fn=lambda g, c=outcome: g[c].to_numpy(dtype=float),
            reps=reps,
            seed=seed + 10000 + len(rows) * 37,
        )
        rows.append(
            {
                "transition": transition,
                "feedback": "ALL",
                "n_ratings": len(group),
                "n_raters": group["participant_id"].nunique(),
                "n_pairs": group["pair_id"].nunique(),
                "mean": round(float(values.mean()), 6),
                "participant_cluster_bootstrap_ci_low": round(ci_low, 6)
                if np.isfinite(ci_low)
                else np.nan,
                "participant_cluster_bootstrap_ci_high": round(ci_high, 6)
                if np.isfinite(ci_high)
                else np.nan,
                "sd": round(float(values.std(ddof=1)), 6)
                if len(values) > 1
                else np.nan,
                "median": round(float(values.median()), 6),
                "q25": round(float(values.quantile(0.25)), 6),
                "q75": round(float(values.quantile(0.75)), 6),
                "earlier_higher_rate": round(float((values < 0).mean()), 6),
                "tie_rate": round(float((values == 0).mean()), 6),
                "later_higher_rate": round(float((values > 0).mean()), 6),
            }
        )

    return pd.DataFrame(rows)


def add_alignment_columns(
    df: pd.DataFrame,
    outcome: str,
    feedback_col: str,
    prefix: str,
    keep_tolerance: int,
) -> pd.DataFrame:
    result = df.copy()
    score = pd.to_numeric(result[outcome], errors="coerce")
    feedback = result[feedback_col].map(normalize_feedback)

    strict = np.full(len(result), np.nan)
    tolerant = np.full(len(result), np.nan)
    direction_score = np.full(len(result), np.nan)
    keep_abs_deviation = np.full(len(result), np.nan)

    for i, (s, f) in enumerate(zip(score, feedback)):
        if pd.isna(s):
            continue
        s = float(s)

        if f == "more":
            strict[i] = int(s > 0)
            tolerant[i] = int(s > 0)
            direction_score[i] = s
        elif f == "less":
            strict[i] = int(s < 0)
            tolerant[i] = int(s < 0)
            direction_score[i] = -s
        elif f == "keep":
            strict[i] = int(s == 0)
            tolerant[i] = int(abs(s) <= keep_tolerance)
            keep_abs_deviation[i] = abs(s)

    result[f"{prefix}_strict_alignment"] = strict
    result[f"{prefix}_tolerant_alignment"] = tolerant
    result[f"{prefix}_requested_direction_score"] = direction_score
    result[f"{prefix}_keep_abs_deviation"] = keep_abs_deviation
    return result


def alignment_summary(
    df: pd.DataFrame,
    prefix: str,
    feedback_col: str,
    reps: int,
    seed: int,
) -> pd.DataFrame:
    rows: list[dict[str, object]] = []
    strict_col = f"{prefix}_strict_alignment"
    tolerant_col = f"{prefix}_tolerant_alignment"
    direction_col = f"{prefix}_requested_direction_score"
    deviation_col = f"{prefix}_keep_abs_deviation"

    valid = df[df[feedback_col].isin(["less", "keep", "more"])].copy()

    grouping_specs = [
        (["transition", feedback_col], "transition_feedback"),
        ([feedback_col], "feedback_overall"),
        (["transition"], "transition_overall"),
    ]

    for group_cols, grouping in grouping_specs:
        grouped = valid.groupby(group_cols, dropna=False)
        for keys, group in grouped:
            if not isinstance(keys, tuple):
                keys = (keys,)
            keymap = dict(zip(group_cols, keys))
            strict = pd.to_numeric(group[strict_col], errors="coerce").dropna()
            tolerant = pd.to_numeric(
                group[tolerant_col], errors="coerce"
            ).dropna()
            direction = pd.to_numeric(
                group[direction_col], errors="coerce"
            ).dropna()
            deviation = pd.to_numeric(
                group[deviation_col], errors="coerce"
            ).dropna()

            strict_ci = cluster_bootstrap_ci(
                group[group[strict_col].notna()],
                value_fn=lambda g, c=strict_col: pd.to_numeric(
                    g[c], errors="coerce"
                ).to_numpy(dtype=float),
                reps=reps,
                seed=seed + len(rows) * 41,
            )
            tolerant_ci = cluster_bootstrap_ci(
                group[group[tolerant_col].notna()],
                value_fn=lambda g, c=tolerant_col: pd.to_numeric(
                    g[c], errors="coerce"
                ).to_numpy(dtype=float),
                reps=reps,
                seed=seed + 5000 + len(rows) * 41,
            )

            rows.append(
                {
                    "grouping": grouping,
                    "transition": keymap.get("transition", "ALL"),
                    "feedback": keymap.get(feedback_col, "ALL"),
                    "n_ratings": len(group),
                    "n_raters": group["participant_id"].nunique(),
                    "n_pairs": group["pair_id"].nunique(),
                    "strict_alignment_rate": (
                        round(float(strict.mean()), 6)
                        if len(strict)
                        else np.nan
                    ),
                    "strict_alignment_ci_low": (
                        round(strict_ci[0], 6)
                        if np.isfinite(strict_ci[0])
                        else np.nan
                    ),
                    "strict_alignment_ci_high": (
                        round(strict_ci[1], 6)
                        if np.isfinite(strict_ci[1])
                        else np.nan
                    ),
                    "tolerant_alignment_rate": (
                        round(float(tolerant.mean()), 6)
                        if len(tolerant)
                        else np.nan
                    ),
                    "tolerant_alignment_ci_low": (
                        round(tolerant_ci[0], 6)
                        if np.isfinite(tolerant_ci[0])
                        else np.nan
                    ),
                    "tolerant_alignment_ci_high": (
                        round(tolerant_ci[1], 6)
                        if np.isfinite(tolerant_ci[1])
                        else np.nan
                    ),
                    # For "more"/"less": positive means movement in the
                    # requested direction. Not defined for "keep".
                    "mean_requested_direction_score": (
                        round(float(direction.mean()), 6)
                        if len(direction)
                        else np.nan
                    ),
                    # For "keep": lower is better, with zero being exact stability.
                    "mean_keep_abs_deviation": (
                        round(float(deviation.mean()), 6)
                        if len(deviation)
                        else np.nan
                    ),
                }
            )

    return pd.DataFrame(rows)


def plausibility_summary(
    df: pd.DataFrame,
    reps: int,
    seed: int,
) -> pd.DataFrame:
    working = df[df["plausibility_later"].notna()].copy()
    if working.empty:
        return pd.DataFrame()

    rows: list[dict[str, object]] = []
    grouping_specs = [
        (["transition"], "transition"),
        (["transition", "original_level_of_detail"], "transition_detail_feedback"),
        (["transition", "original_level_of_empathy"], "transition_empathy_feedback"),
        (["original_frequency_of_use"], "frequency_feedback"),
    ]

    for group_cols, grouping in grouping_specs:
        for keys, group in working.groupby(group_cols, dropna=False):
            if not isinstance(keys, tuple):
                keys = (keys,)
            keymap = dict(zip(group_cols, keys))
            values = group["plausibility_later"].astype(float)
            ci_low, ci_high = cluster_bootstrap_ci(
                group,
                value_fn=lambda g: g["plausibility_later"].to_numpy(dtype=float),
                reps=reps,
                seed=seed + len(rows) * 43,
            )
            rows.append(
                {
                    "grouping": grouping,
                    "transition": keymap.get("transition", "ALL"),
                    "detail_feedback": keymap.get(
                        "original_level_of_detail", "ALL"
                    ),
                    "empathy_feedback": keymap.get(
                        "original_level_of_empathy", "ALL"
                    ),
                    "frequency_feedback": keymap.get(
                        "original_frequency_of_use", "ALL"
                    ),
                    "n_ratings": len(group),
                    "n_raters": group["participant_id"].nunique(),
                    "n_pairs": group["pair_id"].nunique(),
                    "mean_plausibility": round(float(values.mean()), 6),
                    "participant_cluster_bootstrap_ci_low": (
                        round(ci_low, 6) if np.isfinite(ci_low) else np.nan
                    ),
                    "participant_cluster_bootstrap_ci_high": (
                        round(ci_high, 6) if np.isfinite(ci_high) else np.nan
                    ),
                    "median_plausibility": round(float(values.median()), 6),
                    "plausible_5_to_7_rate": round(
                        float((values >= 5).mean()), 6
                    ),
                    "neutral_4_rate": round(
                        float((values == 4).mean()), 6
                    ),
                    "implausible_1_to_3_rate": round(
                        float((values <= 3).mean()), 6
                    ),
                }
            )

    # Overall row.
    values = working["plausibility_later"].astype(float)
    ci_low, ci_high = cluster_bootstrap_ci(
        working,
        value_fn=lambda g: g["plausibility_later"].to_numpy(dtype=float),
        reps=reps,
        seed=seed + 99999,
    )
    rows.append(
        {
            "grouping": "overall",
            "transition": "ALL",
            "detail_feedback": "ALL",
            "empathy_feedback": "ALL",
            "frequency_feedback": "ALL",
            "n_ratings": len(working),
            "n_raters": working["participant_id"].nunique(),
            "n_pairs": working["pair_id"].nunique(),
            "mean_plausibility": round(float(values.mean()), 6),
            "participant_cluster_bootstrap_ci_low": (
                round(ci_low, 6) if np.isfinite(ci_low) else np.nan
            ),
            "participant_cluster_bootstrap_ci_high": (
                round(ci_high, 6) if np.isfinite(ci_high) else np.nan
            ),
            "median_plausibility": round(float(values.median()), 6),
            "plausible_5_to_7_rate": round(
                float((values >= 5).mean()), 6
            ),
            "neutral_4_rate": round(float((values == 4).mean()), 6),
            "implausible_1_to_3_rate": round(
                float((values <= 3).mean()), 6
            ),
        }
    )

    return pd.DataFrame(rows)


def pair_level_summary(df: pd.DataFrame) -> pd.DataFrame:
    substantive = df[df["include_in_substantive_analysis"]].copy()
    rows = []

    for pair_id, group in substantive.groupby("pair_id"):
        detail = pd.to_numeric(
            group["detail_later_minus_earlier"], errors="coerce"
        ).dropna()
        empathy = pd.to_numeric(
            group["empathy_later_minus_earlier"], errors="coerce"
        ).dropna()
        plausibility = pd.to_numeric(
            group["plausibility_later"], errors="coerce"
        ).dropna()

        first = group.iloc[0]
        rows.append(
            {
                "pair_id": pair_id,
                "transition": first["transition"],
                "source_participant_id": first.get(
                    "source_participant_id", ""
                ),
                "event_criticality": first.get(
                    "event_criticality_label", ""
                ),
                "traffic_density": first.get(
                    "traffic_density_label", ""
                ),
                "road_type": first.get("road_type_label", ""),
                "original_level_of_detail": first[
                    "original_level_of_detail"
                ],
                "original_level_of_empathy": first[
                    "original_level_of_empathy"
                ],
                "original_frequency_of_use": first[
                    "original_frequency_of_use"
                ],
                "n_detail_raters": len(detail),
                "mean_detail_later_minus_earlier": (
                    round(float(detail.mean()), 6)
                    if len(detail)
                    else np.nan
                ),
                "sd_detail": (
                    round(float(detail.std(ddof=1)), 6)
                    if len(detail) > 1
                    else np.nan
                ),
                "n_empathy_raters": len(empathy),
                "mean_empathy_later_minus_earlier": (
                    round(float(empathy.mean()), 6)
                    if len(empathy)
                    else np.nan
                ),
                "sd_empathy": (
                    round(float(empathy.std(ddof=1)), 6)
                    if len(empathy) > 1
                    else np.nan
                ),
                "n_plausibility_raters": len(plausibility),
                "mean_plausibility": (
                    round(float(plausibility.mean()), 6)
                    if len(plausibility)
                    else np.nan
                ),
                "sd_plausibility": (
                    round(float(plausibility.std(ddof=1)), 6)
                    if len(plausibility) > 1
                    else np.nan
                ),
            }
        )

    return pd.DataFrame(rows)


def fit_mixed_model(
    df: pd.DataFrame,
    outcome: str,
    feedback_col: str,
    output_path: Path,
) -> str:
    """
    Cross-classified linear mixed model:
       rating ~ feedback * transition + scenario + trial order
              + participant random intercept
              + pair variance component

    The slider is ordinal, so this is an approximate analysis. The descriptive
    and bootstrap summaries remain important. The text output explicitly notes
    this limitation.
    """
    try:
        import statsmodels.formula.api as smf
    except Exception as exc:
        message = f"statsmodels unavailable; mixed model skipped: {exc}"
        output_path.write_text(message + "\n", encoding="utf-8")
        return message

    model_df = df.copy()
    model_df[outcome] = pd.to_numeric(model_df[outcome], errors="coerce")
    model_df = model_df[
        model_df[outcome].notna()
        & model_df[feedback_col].isin(["less", "keep", "more"])
    ].copy()

    if len(model_df) < 20:
        message = f"Too few usable rows ({len(model_df)}) for mixed model."
        output_path.write_text(message + "\n", encoding="utf-8")
        return message

    terms = [
        f'C({feedback_col}, Treatment(reference="keep")) * C(transition)'
    ]

    for optional in (
        "event_criticality_label",
        "traffic_density_label",
        "road_type_label",
    ):
        if optional in model_df.columns and model_df[optional].nunique() > 1:
            terms.append(f"C({optional})")

    if "trial_number" in model_df.columns:
        model_df["trial_number"] = pd.to_numeric(
            model_df["trial_number"], errors="coerce"
        )
        if model_df["trial_number"].notna().any():
            terms.append("trial_number")

    formula = outcome + " ~ " + " + ".join(terms)

    text_lines = [
        f"Outcome: {outcome}",
        f"Rows: {len(model_df)}",
        f"Raters: {model_df['participant_id'].nunique()}",
        f"Pairs: {model_df['pair_id'].nunique()}",
        "",
        "NOTE: The -3..+3 response is ordinal. This linear mixed model treats",
        "it as approximately continuous. Use it together with the descriptive",
        "and participant-cluster-bootstrap results rather than as the sole analysis.",
        "",
        f"Formula: {formula}",
        "",
    ]

    try:
        with warnings.catch_warnings(record=True) as caught:
            warnings.simplefilter("always")
            model = smf.mixedlm(
                formula,
                model_df,
                groups=model_df["participant_id"],
                re_formula="1",
                vc_formula={"pair": "0 + C(pair_id)"},
            )
            result = model.fit(
                reml=False,
                method="lbfgs",
                maxiter=2000,
                disp=False,
            )

        text_lines.append(str(result.summary()))
        if caught:
            text_lines.append("\nWarnings:")
            text_lines.extend(f"- {warning.message}" for warning in caught)

        output_path.write_text("\n".join(text_lines) + "\n", encoding="utf-8")
        return "ok"
    except Exception as exc:
        # Fallback: OLS with participant-cluster-robust SEs.
        text_lines.extend(
            [
                "Mixed model failed to converge/fit:",
                repr(exc),
                "",
                "Fallback: OLS with participant-cluster-robust standard errors.",
                "This accounts for repeated observations within human raters but",
                "does not model pair-level dependence as fully as the intended",
                "cross-classified mixed model.",
                "",
            ]
        )
        try:
            ols = smf.ols(formula, data=model_df).fit(
                cov_type="cluster",
                cov_kwds={"groups": model_df["participant_id"]},
            )
            text_lines.append(str(ols.summary()))
            output_path.write_text(
                "\n".join(text_lines) + "\n",
                encoding="utf-8",
            )
            return "fallback_ols"
        except Exception as fallback_exc:
            text_lines.extend(
                [
                    "",
                    "Fallback OLS also failed:",
                    repr(fallback_exc),
                ]
            )
            output_path.write_text(
                "\n".join(text_lines) + "\n",
                encoding="utf-8",
            )
            return "failed"


def make_figures(
    df: pd.DataFrame,
    output_dir: Path,
    dataset_label: str,
) -> None:
    try:
        import matplotlib.pyplot as plt
    except Exception:
        return

    figures_dir = output_dir / "figures"
    figures_dir.mkdir(parents=True, exist_ok=True)

    feedback_order = ["less", "keep", "more"]

    for outcome, feedback_col, title, ylabel, filename in (
        (
            "detail_later_minus_earlier",
            "original_level_of_detail",
            f"Detail ratings by requested change ({dataset_label})",
            "Later session − earlier session",
            "detail_by_feedback.png",
        ),
        (
            "empathy_later_minus_earlier",
            "original_level_of_empathy",
            f"Empathy ratings by requested change ({dataset_label})",
            "Later session − earlier session",
            "empathy_by_feedback.png",
        ),
    ):
        working = df[
            df[outcome].notna()
            & df[feedback_col].isin(feedback_order)
        ].copy()
        if working.empty:
            continue

        transitions = sorted(working["transition"].unique())
        x = np.arange(len(feedback_order))
        width = 0.8 / max(1, len(transitions))

        fig, ax = plt.subplots(figsize=(9, 5.5))
        for j, transition in enumerate(transitions):
            means = []
            errors = []
            for feedback in feedback_order:
                values = working.loc[
                    (working["transition"] == transition)
                    & (working[feedback_col] == feedback),
                    outcome,
                ].astype(float)
                means.append(values.mean() if len(values) else np.nan)
                if len(values) > 1:
                    errors.append(
                        1.96 * values.std(ddof=1) / math.sqrt(len(values))
                    )
                else:
                    errors.append(np.nan)

            positions = x - 0.4 + width / 2 + j * width
            ax.bar(
                positions,
                means,
                width=width,
                yerr=errors,
                capsize=3,
                label=transition,
            )

        ax.axhline(0, linewidth=1)
        ax.set_xticks(x)
        ax.set_xticklabels(["Less", "Keep", "More"])
        ax.set_xlabel("Original participant feedback")
        ax.set_ylabel(ylabel)
        ax.set_title(title)
        ax.legend(title="Transition")
        fig.tight_layout()
        fig.savefig(figures_dir / filename, dpi=180)
        plt.close(fig)

    plaus = df[df["plausibility_later"].notna()].copy()
    if not plaus.empty:
        fig, ax = plt.subplots(figsize=(8, 5))
        counts = (
            plaus["plausibility_later"]
            .astype(int)
            .value_counts()
            .reindex(range(1, 8), fill_value=0)
        )
        ax.bar(counts.index, counts.values)
        ax.set_xlabel("Plausibility rating")
        ax.set_ylabel("Number of ratings")
        ax.set_title(f"Plausibility distribution ({dataset_label})")
        ax.set_xticks(range(1, 8))
        fig.tight_layout()
        fig.savefig(
            figures_dir / "plausibility_distribution.png",
            dpi=180,
        )
        plt.close(fig)


def write_dataset_analysis(
    df: pd.DataFrame,
    output_dir: Path,
    label: str,
    cfg: QCConfig,
    reps: int,
    seed: int,
) -> dict[str, object]:
    output_dir.mkdir(parents=True, exist_ok=True)

    substantive = df[df["include_in_substantive_analysis"]].copy()

    # Directional agreement compares different incidents with the same profile.
    # It describes perceived differences conditional on the earlier feedback.
    direct = substantive[
        substantive["original_review_match_status"].str.lower()
        == "clean_exact_match"
    ].copy()

    direct = add_alignment_columns(
        direct,
        outcome="detail_later_minus_earlier",
        feedback_col="original_level_of_detail",
        prefix="detail",
        keep_tolerance=cfg.keep_tolerance,
    )
    direct = add_alignment_columns(
        direct,
        outcome="empathy_later_minus_earlier",
        feedback_col="original_level_of_empathy",
        prefix="empathy",
        keep_tolerance=cfg.keep_tolerance,
    )

    substantive.to_csv(
        output_dir / "substantive_rows.csv",
        index=False,
    )
    direct.to_csv(
        output_dir / "direct_feedback_analysis_rows.csv",
        index=False,
    )

    detail_summary = descriptive_group_summary(
        direct,
        outcome="detail_later_minus_earlier",
        feedback_col="original_level_of_detail",
        reps=reps,
        seed=seed,
    )
    detail_summary.to_csv(
        output_dir / "detail_summary.csv",
        index=False,
    )

    empathy_summary = descriptive_group_summary(
        direct,
        outcome="empathy_later_minus_earlier",
        feedback_col="original_level_of_empathy",
        reps=reps,
        seed=seed + 101,
    )
    empathy_summary.to_csv(
        output_dir / "empathy_summary.csv",
        index=False,
    )

    detail_alignment = alignment_summary(
        direct,
        prefix="detail",
        feedback_col="original_level_of_detail",
        reps=reps,
        seed=seed + 201,
    )
    detail_alignment.to_csv(
        output_dir / "detail_alignment.csv",
        index=False,
    )

    empathy_alignment = alignment_summary(
        direct,
        prefix="empathy",
        feedback_col="original_level_of_empathy",
        reps=reps,
        seed=seed + 301,
    )
    empathy_alignment.to_csv(
        output_dir / "empathy_alignment.csv",
        index=False,
    )

    plaus = plausibility_summary(
        substantive,
        reps=reps,
        seed=seed + 401,
    )
    plaus.to_csv(
        output_dir / "plausibility_summary.csv",
        index=False,
    )

    pair_summary = pair_level_summary(substantive)
    pair_summary.to_csv(
        output_dir / "pair_level_summary.csv",
        index=False,
    )

    model_dir = output_dir / "models"
    model_dir.mkdir(parents=True, exist_ok=True)
    detail_model_status = fit_mixed_model(
        direct,
        outcome="detail_later_minus_earlier",
        feedback_col="original_level_of_detail",
        output_path=model_dir / "detail_mixed_model.txt",
    )
    empathy_model_status = fit_mixed_model(
        direct,
        outcome="empathy_later_minus_earlier",
        feedback_col="original_level_of_empathy",
        output_path=model_dir / "empathy_mixed_model.txt",
    )

    # Plausibility model: descriptive covariate model.
    plaus_model_status = "not_run"
    plaus_model_path = model_dir / "plausibility_mixed_model.txt"
    plaus_df = substantive[substantive["plausibility_later"].notna()].copy()
    if len(plaus_df) >= 20:
        try:
            import statsmodels.formula.api as smf

            formula_terms = ["C(transition)", "trial_number"]
            for col in (
                "event_criticality_label",
                "traffic_density_label",
                "road_type_label",
            ):
                if col in plaus_df.columns and plaus_df[col].nunique() > 1:
                    formula_terms.append(f"C({col})")
            formula = "plausibility_later ~ " + " + ".join(formula_terms)
            model = smf.mixedlm(
                formula,
                plaus_df,
                groups=plaus_df["participant_id"],
                re_formula="1",
                vc_formula={"pair": "0 + C(pair_id)"},
            )
            with warnings.catch_warnings(record=True) as caught:
                warnings.simplefilter("always")
                result = model.fit(
                    reml=False,
                    method="lbfgs",
                    maxiter=2000,
                    disp=False,
                )
            lines = [
                "Plausibility mixed model",
                "",
                "NOTE: plausibility is a 1-7 ordinal scale; this model treats it",
                "as approximately continuous.",
                "",
                f"Formula: {formula}",
                "",
                str(result.summary()),
            ]
            if caught:
                lines.append("\nWarnings:")
                lines.extend(f"- {w.message}" for w in caught)
            plaus_model_path.write_text(
                "\n".join(lines) + "\n",
                encoding="utf-8",
            )
            plaus_model_status = "ok"
        except Exception as exc:
            plaus_model_path.write_text(
                f"Plausibility mixed model could not be fit:\n{exc!r}\n",
                encoding="utf-8",
            )
            plaus_model_status = "failed"
    else:
        plaus_model_path.write_text(
            f"Too few plausibility rows ({len(plaus_df)}) to fit model.\n",
            encoding="utf-8",
        )

    make_figures(substantive, output_dir, label)

    return {
        "label": label,
        "substantive_rows": len(substantive),
        "direct_clean_review_rows": len(direct),
        "raters": substantive["participant_id"].nunique(),
        "pairs": substantive["pair_id"].nunique(),
        "plausibility_rows": int(
            substantive["plausibility_later"].notna().sum()
        ),
        "detail_model_status": detail_model_status,
        "empathy_model_status": empathy_model_status,
        "plausibility_model_status": plaus_model_status,
    }


def build_report(
    raw: pd.DataFrame,
    quality: pd.DataFrame,
    summaries: list[dict[str, object]],
    cfg: QCConfig,
    output_path: Path,
) -> None:
    attention_rows = raw[raw["is_attention_check"]]
    substantive_rows = raw[raw["include_in_substantive_analysis"]]

    lines = [
        "LLM Pairwise Web Study Analysis",
        "=" * 34,
        "",
        f"Analysis script version: {APP_ANALYSIS_VERSION}",
        f"Export rows: {len(raw)}",
        f"Unique questionnaire participants: {raw['participant_id'].nunique()}",
        f"Attention-check rows: {len(attention_rows)}",
        f"Substantive comparison rows: {len(substantive_rows)}",
        "",
        "Attention quality rule",
        "----------------------",
        f"Minimum completed checks: {cfg.min_attention_checks}",
        f"Required pass rate: {cfg.attention_pass_threshold:.2%}",
        f"'Keep' tolerant alignment: |rating| <= {cfg.keep_tolerance}",
        "",
    ]

    if len(quality):
        counts = quality["attention_qc_status"].value_counts()
        lines.extend(
            [
                f"Attention-qualified raters: "
                f"{int(quality['attention_qualified'].sum())}",
                f"Pass: {int(counts.get('pass', 0))}",
                f"Fail: {int(counts.get('fail', 0))}",
                f"Insufficient checks: {int(counts.get('insufficient_checks', 0))}",
                "",
            ]
        )

    lines.extend(
        [
            "Generated analysis datasets",
            "---------------------------",
        ]
    )
    for summary in summaries:
        lines.extend(
            [
                f"{summary['label']}:",
                f"  substantive rows: {summary['substantive_rows']}",
                f"  clean-review rows for direct feedback tests: "
                f"{summary['direct_clean_review_rows']}",
                f"  raters: {summary['raters']}",
                f"  unique pairs: {summary['pairs']}",
                f"  completed plausibility ratings: "
                f"{summary['plausibility_rows']}",
                f"  detail model: {summary['detail_model_status']}",
                f"  empathy model: {summary['empathy_model_status']}",
                f"  plausibility model: {summary['plausibility_model_status']}",
                "",
            ]
        )

    lines.extend(
        [
            "Recommended interpretation",
            "--------------------------",
            "1. Use detail_alignment.csv and empathy_alignment.csv for the",
            "   most direct answer to whether the LLM changed in the direction",
            "   requested by the original participant.",
            "",
            "2. For 'more' and 'less', requested_direction_score > 0 means",
            "   the later session moved in the requested direction.",
            "",
            "3. For 'keep', exact zero is strict success; the tolerant metric",
            "   accepts small movements within the configured tolerance.",
            "",
            "4. Compare analysis_all_raters with analysis_attention_qualified.",
            "   Large differences indicate sensitivity to questionnaire quality.",
            "",
            "5. Treat the mixed models as approximate because the response",
            "   scales are ordinal. Report the descriptive distributions and",
            "   participant-cluster-bootstrap confidence intervals as well.",
            "",
            "6. Plausibility is an absolute 1-7 judgment of the later-session",
            "   output. It answers a different question than the comparative",
            "   detail/empathy ratings.",
            "",
            "7. Rows lacking original_review_match_status='clean_exact_match'",
            "   are retained in substantive_rows.csv but excluded from the",
            "   direct more/less/keep feedback-direction analysis.",
            "",
        ]
    )

    output_path.write_text("\n".join(lines), encoding="utf-8")


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Analyze the LLM pairwise web-study admin CSV export."
    )
    parser.add_argument(
        "export_csv",
        type=Path,
        help="CSV downloaded from the study admin dashboard.",
    )
    parser.add_argument(
        "--output-dir",
        type=Path,
        default=Path("study_analysis"),
    )
    parser.add_argument(
        "--min-attention-checks",
        type=int,
        default=2,
        help=(
            "Minimum number of completed attention checks required to be "
            "classified as attention-qualified. Default: 2."
        ),
    )
    parser.add_argument(
        "--attention-pass-threshold",
        type=float,
        default=0.80,
        help="Minimum attention-check pass rate. Default: 0.80.",
    )
    parser.add_argument(
        "--keep-tolerance",
        type=int,
        choices=[0, 1, 2, 3],
        default=1,
        help=(
            "For 'keep' feedback, absolute rating <= this value counts as "
            "tolerant alignment. Strict alignment is always exactly zero. "
            "Default: 1."
        ),
    )
    parser.add_argument(
        "--bootstrap-reps",
        type=int,
        default=2000,
        help="Participant-cluster bootstrap repetitions. Default: 2000.",
    )
    parser.add_argument(
        "--seed",
        type=int,
        default=20260810,
    )
    return parser.parse_args()


def main() -> int:
    args = parse_args()

    if not args.export_csv.exists():
        raise SystemExit(f"Export CSV not found: {args.export_csv}")
    if args.min_attention_checks < 0:
        raise SystemExit("--min-attention-checks cannot be negative.")
    if not 0 <= args.attention_pass_threshold <= 1:
        raise SystemExit("--attention-pass-threshold must be between 0 and 1.")
    if args.bootstrap_reps < 0:
        raise SystemExit("--bootstrap-reps cannot be negative.")

    args.output_dir.mkdir(parents=True, exist_ok=True)

    cfg = QCConfig(
        min_attention_checks=args.min_attention_checks,
        attention_pass_threshold=args.attention_pass_threshold,
        keep_tolerance=args.keep_tolerance,
    )

    raw = read_export(args.export_csv)
    raw.to_csv(args.output_dir / "normalized_export.csv", index=False)

    quality = participant_quality(raw, cfg)
    quality.to_csv(
        args.output_dir / "participant_quality.csv",
        index=False,
    )

    raw_with_qc = raw.merge(
        quality[
            [
                "participant_id",
                "attention_qc_status",
                "attention_qualified",
                "questionnaire_complete",
                "paper_primary",
            ]
        ],
        on="participant_id",
        how="left",
        validate="many_to_one",
    )
    raw_with_qc.to_csv(
        args.output_dir / "export_with_quality_flags.csv",
        index=False,
    )

    all_substantive = raw_with_qc[
        raw_with_qc["include_in_substantive_analysis"]
    ].copy()

    qualified_ids = set(
        quality.loc[
            quality["attention_qualified"] == 1,
            "participant_id",
        ].astype(str)
    )
    attention_qualified = all_substantive[
        all_substantive["participant_id"].astype(str).isin(qualified_ids)
    ].copy()

    summaries = []
    primary = all_substantive[all_substantive["paper_primary"].eq(1)]
    if not primary.empty:
        summaries.append(write_dataset_analysis(
            primary, args.output_dir / "analysis_paper_primary", label="paper_primary",
            cfg=cfg, reps=args.bootstrap_reps, seed=args.seed,
        ))
    summaries.append(
        write_dataset_analysis(
            all_substantive,
            args.output_dir / "analysis_all_raters",
            label="all_raters",
            cfg=cfg,
            reps=args.bootstrap_reps,
            seed=args.seed,
        )
    )

    summaries.append(
        write_dataset_analysis(
            attention_qualified,
            args.output_dir / "analysis_attention_qualified",
            label="attention_qualified",
            cfg=cfg,
            reps=args.bootstrap_reps,
            seed=args.seed + 1000,
        )
    )

    # Explicitly save excluded/insufficient participants.
    quality[quality["attention_qualified"] == 0].to_csv(
        args.output_dir / "participants_not_attention_qualified.csv",
        index=False,
    )

    # Attention-check item diagnostics.
    checks = raw_with_qc[raw_with_qc["is_attention_check"]].copy()
    if not checks.empty:
        check_summary = (
            checks.groupby(
                [
                    "attention_expected_detail",
                    "attention_expected_empathy",
                ],
                dropna=False,
            )
            .agg(
                n=("assignment_id", "size")
                if "assignment_id" in checks.columns
                else ("participant_id", "size"),
                pass_rate=("attention_check_passed_num", "mean"),
            )
            .reset_index()
        )
        check_summary.to_csv(
            args.output_dir / "attention_check_item_summary.csv",
            index=False,
        )
        checks.to_csv(
            args.output_dir / "attention_check_rows.csv",
            index=False,
        )

    build_report(
        raw,
        quality,
        summaries,
        cfg,
        args.output_dir / "ANALYSIS_REPORT.txt",
    )

    print("")
    print("Analysis complete.")
    print(f"Input:  {args.export_csv.resolve()}")
    print(f"Output: {args.output_dir.resolve()}")
    print("")
    preferred = "analysis_paper_primary" if not primary.empty else "analysis_attention_qualified"
    print("Start with:")
    print(f"  {args.output_dir / 'ANALYSIS_REPORT.txt'}")
    print(
        f"  {args.output_dir / preferred / 'detail_alignment.csv'}"
    )
    print(
        f"  {args.output_dir / preferred / 'empathy_alignment.csv'}"
    )
    print(
        f"  {args.output_dir / preferred / 'plausibility_summary.csv'}"
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
