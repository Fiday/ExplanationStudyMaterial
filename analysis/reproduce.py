"""Reproduce the reviewer-requested comparisons from the three distributed CSVs."""
import argparse
from pathlib import Path
import sys
import tempfile

import numpy as np
import pandas as pd

from ordinal_models import OrdinalModel, design, lrt


ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "LLMStudy-Windows-x64"))
from demo_data import ensure_demo
CONTEXT = ["criticality", "traffic", "highway"]
KEY = ["participant", "session", *CONTEXT]
NAMES = dict(participantId="participant", sessionIndex="session",
             scenarioSetting_eventCriticality="criticality",
             scenarioSetting_trafficDensity="traffic", scenarioSetting_roadType="highway")
LABELS = {"levelOfDetail": ["Less", "Keep", "More"], "levelOfEmpathy": ["Less", "Keep", "More"],
          "frequencyOfUse": ["Keep", "Less", "Never"]}


def read_trials(data):
    ratings = pd.read_csv(data / "UserDataCombined.csv").rename(columns=NAMES)
    generated = pd.read_csv(data / "CombinedExplanations.csv").rename(columns=NAMES)
    trials = ratings.merge(generated[KEY + ["incidentId", "type", "input"]], on=KEY,
                           how="outer", validate="one_to_one", indicator=True)
    if not trials["_merge"].eq("both").all() or not trials["type"].isin([False, True]).all():
        raise ValueError("Each opportunity must match exactly one generated explanation.")
    if not trials["ExplanationGiven"].eq(trials["type"].astype(int)).all():
        raise ValueError("The two provision flags disagree.")
    trials["shown"] = trials["ExplanationGiven"].eq(1)
    trials["incident"] = trials["session"].astype(str) + "_" + trials["incidentId"].astype(str)
    trials["words"] = trials["input"].str.count(r"[A-Za-z0-9]+(?:['’-][A-Za-z0-9]+)*")
    for name, labels in LABELS.items():
        if (not trials.loc[trials.shown, name].isin([1, 2, 3]).all()
                or trials.loc[~trials.shown, name].notna().any()):
            raise ValueError(f"Unexpected rating or missingness in {name}.")
        trials[name + "_label"] = trials[name].map(dict(enumerate(labels, 1)))
    # Independent text check for the earlier rated incidents with exact matches.
    prior = pd.read_csv(data / "feedback_transition_rows.csv").rename(columns={
        "participantId": "participant", "fromSession": "session", "eventCriticality": "criticality",
        "trafficDensity": "traffic", "roadType": "highway", "previousIncidentId": "incidentId"})
    prior = prior.loc[prior.reviewMatchStatus.eq("clean_exact_match")]
    matches = prior.merge(trials, on=KEY + ["incidentId"], how="left", validate="one_to_one",
                          suffixes=("_text", "_numeric"), indicator="matched_rating")
    if not matches.matched_rating.eq("both").all():
        raise ValueError("A clean transition does not identify an earlier incident.")
    for name in LABELS:
        if not matches[name + "_text"].str.split().str[0].str.title().eq(matches[name + "_label"]).all():
            raise ValueError(f"Numeric and recorded text labels disagree for {name}.")
    print(f"{len(trials)} opportunities, {trials.shown.sum()} presented, "
          f"{len(matches)} earlier ratings checked against text on all three dimensions.")
    return trials.sort_values(KEY)


def summarize(trials, out):
    shown = trials.loc[trials.shown].copy()
    for column, file in [("session", "detail_by_session"), ("frequencyOfUse_label", "frequency_detail")]:
        table = pd.crosstab(shown[column], shown["levelOfDetail_label"]).reindex(columns=LABELS["levelOfDetail"])
        table.to_csv(out / f"{file}.csv")
    trials.groupby("session").agg(opportunities=("shown", "size"), presented=("shown", "sum"),
                                 all_mean_words=("words", "mean")).join(
        shown.groupby("session").words.mean().rename("presented_mean_words")
    ).to_csv(out / "provision_and_length.csv")
    grouped = ["participant", *CONTEXT]
    in_all = trials.groupby(grouped).shown.transform("sum").eq(3)
    cohort = trials[in_all]
    pd.crosstab(cohort.session, cohort.levelOfDetail_label).to_csv(out / "all_three_presented.csv")
    # Draw entire participants with replacement, keeping their ratings together.
    keep = shown.frequencyOfUse_label.eq("Keep")
    less_detail = shown.levelOfDetail_label.eq("Less")
    counts = pd.DataFrame({"keep_less": keep & less_detail, "keep": keep,
                           "reduced_less": ~keep & less_detail, "reduced": ~keep})
    counts = counts.groupby(shown.participant).sum().to_numpy()
    def difference(v):
        return v[..., 2] / v[..., 3] - v[..., 0] / v[..., 1]
    samples = np.random.default_rng(20261102).integers(len(counts), size=(20000, len(counts)))
    totals = counts[samples].sum(axis=1)
    totals = totals[(totals[:, 1] > 0) & (totals[:, 3] > 0)]
    lo, hi = np.quantile(difference(totals), [.025, .975])
    pd.Series({"difference": difference(counts.sum(axis=0)), "lower": lo, "upper": hi}
              ).to_csv(out / "less_detail_rate_difference.csv", header=["proportion"])
    summaries = []
    for session in (1, 2):
        pairs = trials[trials.session.eq(session)].merge(trials[trials.session.eq(session + 1)],
                    on=grouped, validate="one_to_one", suffixes=("_early", "_late"))
        early = pairs["levelOfDetail_label_early"].fillna("Suppressed")
        late = pairs["levelOfDetail_label_late"].fillna("Suppressed")
        levels = LABELS["levelOfDetail"] + ["Suppressed"]
        pd.crosstab(early, late).reindex(index=levels, columns=levels, fill_value=0).to_csv(
            out / f"detail_transitions_{session}_to_{session + 1}.csv")
        both = pairs[pairs.shown_early & pairs.shown_late]
        change = both.words_late - both.words_early
        by_person = change.groupby(both.participant).agg(["sum", "count"]).to_numpy()
        draws = np.random.default_rng(20261102).integers(len(by_person), size=(20000, len(by_person)))
        boot = by_person[draws].sum(axis=1)
        lo, hi = np.quantile(boot[:, 0] / boot[:, 1], [.025, .975])
        summaries.append([session, session + 1, len(both), change.mean(), lo, hi])
    pd.DataFrame(summaries, columns=["from_session", "to_session", "both_presented", "mean_word_change", "lower", "upper"]
                 ).to_csv(out / "matched_length.csv", index=False)


def fit_models(trials, out):
    d = trials.loc[trials.shown].copy()
    d["frequency"] = d["frequencyOfUse_label"]
    groups = {"participant": d.participant, "incident": d.incident}
    estimates, tests = [], []

    def fit(name, y, x, terms, random=groups, method="laplace"):
        print(f"Fitting {name} ...", flush=True)
        result = OrdinalModel(y, x, terms, random, method=method, nq=15).fit()
        if not result["optimizer_success"] or result["hessian_min_eigenvalue"] <= 0:
            raise RuntimeError(f"Check numerical convergence for {name}.")
        estimates.extend(dict(model=name, **row) for row in result["terms"])
        return result

    x, terms = design(d)
    participant = {"participant": d.participant}
    for outcome in ("frequencyOfUse", "levelOfDetail", "levelOfEmpathy"):
        fit(outcome + "_participant", d[outcome], x, terms, participant, "agq")
        full = fit(outcome + "_crossed", d[outcome], x, terms)
        reduced = fit(outcome + "_no_session", d[outcome], x[:, 2:5], terms[2:5])
        tests.append(dict(test=outcome + "_session", **lrt(full, reduced, 4)))
        if outcome == "frequencyOfUse":
            keep = [0, 1, 3, 4]
            reduced = fit("frequency_no_criticality", d[outcome], x[:, keep], [terms[i] for i in keep])
            tests.append(dict(test="frequency_joint_criticality", **lrt(full, reduced, 3)))
    x, terms = design(d, interaction=False, association=True)
    full = fit("detail_frequency", d.levelOfDetail, x, terms)
    reduced = fit("detail_frequency_null", d.levelOfDetail, x[:, :5], terms[:5])
    tests.append(dict(test="detail_frequency_association", **lrt(full, reduced, 2)))
    pd.DataFrame(estimates).to_csv(out / "model_coefficients.csv", index=False)
    pd.DataFrame(tests).to_csv(out / "likelihood_ratio_tests.csv", index=False)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--models", action="store_true", help="also fit ordinal mixed models")
    parser.add_argument("--output", type=Path, default=Path(__file__).with_name("output"))
    parser.add_argument("--inputs", type=Path, help="directory of three authorized study exports; omit for a synthetic demonstration")
    args = parser.parse_args()
    if args.models and args.inputs is None:
        parser.error("--models requires --inputs with the empirical study exports")
    args.output.mkdir(parents=True, exist_ok=True)
    if args.inputs is None:
        print("Synthetic demonstration: all values are fictional.")
        with tempfile.TemporaryDirectory() as tmp:
            trials = read_trials(ensure_demo(Path(tmp) / "demo"))
    else:
        trials = read_trials(args.inputs)
    summarize(trials, args.output)
    if args.models:
        fit_models(trials, args.output)
    print(f"Results written to {args.output}")
