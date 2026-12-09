#!/usr/bin/env python3
"""Analyze decision consistency and generated-content similarity.

The content analysis reports two transparent automated proxies:
word/bigram TF--IDF cosine similarity and latent-semantic-analysis (LSA)
cosine similarity. These are reproducible corpus-based measures, not a
substitute for independent human judgments of semantic equivalence.
"""

from __future__ import annotations

import argparse
import json
from itertools import combinations
from pathlib import Path

import numpy as np
import pandas as pd
from sklearn.decomposition import TruncatedSVD
from sklearn.feature_extraction.text import TfidfVectorizer
from sklearn.metrics.pairwise import cosine_similarity
from sklearn.preprocessing import normalize


def mean_upper_triangle(matrix: np.ndarray) -> float:
    values = matrix[np.triu_indices_from(matrix, k=1)]
    return float(values.mean())


def pairwise_scores(matrix, indices: np.ndarray) -> np.ndarray:
    similarities = cosine_similarity(matrix[indices])
    return similarities[np.triu_indices_from(similarities, k=1)]


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--raw-runs",
        default="GPTReliabilityTesting/consistency_results_balanced/raw_runs.csv",
    )
    parser.add_argument(
        "--output-dir",
        default="outputs/reliability_content",
    )
    parser.add_argument("--seed", type=int, default=1784533045)
    args = parser.parse_args()

    output_dir = Path(args.output_dir)
    output_dir.mkdir(parents=True, exist_ok=True)
    runs = pd.read_csv(args.raw_runs)
    runs = runs.loc[(runs["status"] == "ok") & runs["output_input"].notna()].copy()
    runs.reset_index(drop=True, inplace=True)

    vectorizer = TfidfVectorizer(
        lowercase=True,
        strip_accents="unicode",
        ngram_range=(1, 2),
        min_df=2,
        sublinear_tf=True,
    )
    tfidf = vectorizer.fit_transform(runs["output_input"].astype(str))
    component_count = min(100, tfidf.shape[0] - 1, tfidf.shape[1] - 1)
    lsa = normalize(
        TruncatedSVD(n_components=component_count, random_state=args.seed).fit_transform(
            tfidf
        )
    )

    rows = []
    within_tfidf = []
    within_lsa = []
    for prompt_id, group in runs.groupby("prompt_id", sort=False):
        indices = group.index.to_numpy()
        tfidf_scores = pairwise_scores(tfidf, indices)
        lsa_scores = pairwise_scores(lsa, indices)
        within_tfidf.extend(tfidf_scores)
        within_lsa.extend(lsa_scores)
        unique_normalized = (
            group["output_input"]
            .str.lower()
            .str.replace(r"\s+", " ", regex=True)
            .str.strip()
            .nunique()
        )
        rows.append(
            {
                "prompt_id": prompt_id,
                "original_type": group["original_type"].iloc[0],
                "n_runs": len(group),
                "audio_rate": group["is_audio"].mean(),
                "decision_pairwise_agreement": mean_upper_triangle(
                    np.equal.outer(
                        group["predicted_type"].to_numpy(),
                        group["predicted_type"].to_numpy(),
                    ).astype(float)
                ),
                "mean_pairwise_tfidf_cosine": tfidf_scores.mean(),
                "mean_pairwise_lsa_cosine": lsa_scores.mean(),
                "minimum_pairwise_lsa_cosine": lsa_scores.min(),
                "unique_normalized_explanations": unique_normalized,
            }
        )

    rng = np.random.default_rng(args.seed)
    prompt_ids = runs["prompt_id"].to_numpy()
    unmatched_a = []
    unmatched_b = []
    while len(unmatched_a) < len(within_lsa):
        a = rng.integers(0, len(runs), size=len(within_lsa))
        b = rng.integers(0, len(runs), size=len(within_lsa))
        valid = prompt_ids[a] != prompt_ids[b]
        unmatched_a.extend(a[valid].tolist())
        unmatched_b.extend(b[valid].tolist())
    unmatched_a = np.asarray(unmatched_a[: len(within_lsa)])
    unmatched_b = np.asarray(unmatched_b[: len(within_lsa)])
    baseline_tfidf = np.asarray(tfidf[unmatched_a].multiply(tfidf[unmatched_b]).sum(axis=1)).ravel()
    baseline_lsa = np.sum(lsa[unmatched_a] * lsa[unmatched_b], axis=1)

    per_prompt = pd.DataFrame(rows)
    per_prompt.to_csv(output_dir / "per_prompt_content_similarity.csv", index=False)
    summary = {
        "n_prompts": int(per_prompt.shape[0]),
        "n_runs": int(runs.shape[0]),
        "pairs_per_prompt": int(len(list(combinations(range(20), 2)))),
        "within_prompt_pair_count": int(len(within_lsa)),
        "decision": {
            "mean_prompt_pairwise_agreement": float(
                per_prompt["decision_pairwise_agreement"].mean()
            ),
            "prompts_with_perfect_agreement": int(
                (per_prompt["decision_pairwise_agreement"] == 1).sum()
            ),
        },
        "content_similarity": {
            "tfidf_cosine": {
                "within_prompt_mean": float(np.mean(within_tfidf)),
                "within_prompt_median": float(np.median(within_tfidf)),
                "unmatched_prompt_baseline_mean": float(baseline_tfidf.mean()),
            },
            "lsa_cosine": {
                "within_prompt_mean": float(np.mean(within_lsa)),
                "within_prompt_median": float(np.median(within_lsa)),
                "within_prompt_5th_percentile": float(
                    np.quantile(within_lsa, 0.05)
                ),
                "unmatched_prompt_baseline_mean": float(baseline_lsa.mean()),
            },
            "interpretation_limit": (
                "TF-IDF and LSA quantify reproducible lexical and corpus-level "
                "content overlap; they do not establish human-rated semantic "
                "equivalence or factual correctness."
            ),
        },
    }
    (output_dir / "summary.json").write_text(
        json.dumps(summary, indent=2) + "\n", encoding="utf-8"
    )
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
