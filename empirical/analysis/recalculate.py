"""Recalculate the manuscript's descriptive statistics using only Python's standard library."""

import argparse
import csv
import json
import math
import re
import statistics
from collections import Counter, defaultdict
from pathlib import Path


CONTENT = {"1": "Less", "2": "Keep", "3": "More"}
FREQUENCY = {"1": "Keep", "2": "Less", "3": "Never"}
SCALES = {"levelOfDetail": CONTENT, "levelOfEmpathy": CONTENT, "frequencyOfUse": FREQUENCY}
CONTEXT = ("scenarioSetting_eventCriticality", "scenarioSetting_trafficDensity", "scenarioSetting_roadType")
WORD = re.compile(r"[A-Za-z0-9]+(?:['’-][A-Za-z0-9]+)*")


def read_csv(path):
    with path.open(encoding="utf-8-sig", newline="") as stream:
        reader = csv.reader(stream)
        header = next(row for row in reader if row)
        return [dict(zip(header, row, strict=True)) for row in reader if row]


def write_csv(path, rows):
    with path.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.DictWriter(stream, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)


def key(row):
    return (row["participantId"], int(row["sessionIndex"]), *(row[c] for c in CONTEXT))


def require(condition, message):
    if not condition:
        raise ValueError(message)


def load_trials(inputs):
    trial_rows = read_csv(inputs / "UserDataCombined.csv")
    generation_rows = read_csv(inputs / "CombinedExplanations.csv")
    generation = {key(r): r for r in generation_rows}
    trials = {key(r): r for r in trial_rows}
    require(len(trials) == len(trial_rows) and len(generation) == len(generation_rows)
            and trials.keys() == generation.keys(), "Ratings and generations should match one-to-one.")
    for k, r in trials.items():
        g = generation[k]
        r["shown"] = r["ExplanationGiven"] == "1"
        require(g["type"].lower() in {"true", "false"} and
                r["shown"] == (g["type"].lower() == "true"), "Provision flags disagree.")
        r["incident"] = g["incidentId"]
        r["words"] = len(WORD.findall(g["input"]))
        for field, labels in SCALES.items():
            require(bool(r[field]) == r["shown"], "Preferences should exist only after presentation.")
            if r["shown"]:
                code = float(r[field])
                require(code.is_integer(), "Unexpected non-integer rating.")
                r[field] = labels[str(int(code))]
            else:
                r[field] = "Suppressed"
    checked = 0
    unique = set()
    for history in read_csv(inputs / "feedback_transition_rows.csv"):
        if history["reviewMatchStatus"] != "clean_exact_match":
            continue
        k = (history["participantId"], int(history["fromSession"]), history["eventCriticality"],
             history["trafficDensity"], history["roadType"])
        r = trials[k]
        require(k not in unique and r["incident"] == history["previousIncidentId"],
                "Repeated or mismatched history key.")
        unique.add(k)
        for field in SCALES:
            require(history[field].split()[0].title() == r[field], f"History mismatch for {k} {field}.")
        checked += 1
    return trials, checked


def distributions(trials, out):
    shown = [r for r in trials.values() if r["shown"]]
    sessions = sorted({int(r["sessionIndex"]) for r in shown})
    rows = []
    for s in sessions:
        for criticality in ("all", "low", "high"):
            sample = [r for r in shown if int(r["sessionIndex"]) == s and
                      (criticality == "all" or r[CONTEXT[0]] == {"low": "0", "high": "1"}[criticality])]
            for field, labels in SCALES.items():
                counts = Counter(r[field] for r in sample)
                for label in labels.values():
                    rows.append(dict(session=s, criticality=criticality, outcome=field, response=label,
                                     count=counts[label], presented=len(sample),
                                     percentage=100 * counts[label] / len(sample)))
    write_csv(out / "distributions.csv", rows)
    rows = []
    for freq in FREQUENCY.values():
        sample = [r for r in shown if r["frequencyOfUse"] == freq]
        for label in CONTENT.values():
            n = sum(r["levelOfDetail"] == label for r in sample)
            rows.append(dict(frequency=freq, detail=label, count=n, denominator=len(sample),
                             percentage=100 * n / len(sample)))
    write_csv(out / "frequency_detail.csv", rows)
    rows = []
    for s in sessions:
        sample = [r for r in shown if int(r["sessionIndex"]) == s]
        rows.append(dict(session=s, opportunities=sum(int(r["sessionIndex"]) == s for r in trials.values()),
                         presented=len(sample), mean_words=statistics.mean(r["words"] for r in sample)))
    write_csv(out / "provision_and_length.csv", rows)


def transitions(trials, out):
    grouped = defaultdict(list)
    for (p, s, *context), r in trials.items():
        grouped[(p, *context)].append((s, r))
    flows = Counter()
    reintroduced = []
    for visits in grouped.values():
        visits.sort()
        last_shown = None
        prev = None
        for session, current in visits:
            if prev:
                require(session == int(prev["sessionIndex"]) + 1, "Nonconsecutive sessions.")
                flows[(session - 1, prev["levelOfDetail"], current["levelOfDetail"])] += 1
            if current["shown"]:
                if last_shown and last_shown["frequencyOfUse"] == "Never":
                    reintroduced.append(dict(participant=current["participantId"], session=session,
                                             profile=current["trialId"], previous_session=last_shown["sessionIndex"],
                                             previous_frequency="Never", current_frequency=current["frequencyOfUse"],
                                             detail=current["levelOfDetail"], empathy=current["levelOfEmpathy"]))
                last_shown = current
            prev = current
    write_csv(out / "detail_transitions.csv", [
        dict(from_session=s, to_session=s + 1, prior_detail=a, subsequent_detail=b, count=n)
        for (s, a, b), n in sorted(flows.items())])
    write_csv(out / "reintroduced_after_never.csv", sorted(reintroduced, key=lambda x: x["participant"]))


def trust_statistics(trials, out):
    by_person_session = defaultdict(set)
    for (p, s, *_), r in trials.items():
        by_person_session[(p, s)].add(float(r["STS_mean"]))
    require(all(len(values) == 1 for values in by_person_session.values()),
            "Within-session trials disagree on the STS-AD score.")
    y = {k: next(iter(scores)) for k, scores in by_person_session.items()}
    people = sorted({p for p, s in y})
    sessions = sorted({s for p, s in y})
    require(sessions == [1, 2, 3] and len(y) == len(people) * 3, "Expected a balanced three-session design.")
    means = {s: statistics.mean(y[p, s] for p in people) for s in sessions}
    write_csv(out / "trust_by_session.csv", [
        dict(session=s, participants=len(people), mean=means[s], sd=statistics.stdev(y[p, s] for p in people))
        for s in sessions])
    # Exact ML fit for a balanced random-intercept design: the within-person and person-mean
    # eigenspaces of the compound-symmetric covariance matrix have separate ML variances.
    person_means = {p: statistics.mean(y[p, s] for s in sessions) for p in people}
    grand = statistics.mean(y.values())
    within_var = sum((v - person_means[p] - means[s] + grand) ** 2 for (p, s), v in y.items()) / (2 * len(people))
    between_eigenvalue = 3 * sum((v - grand) ** 2 for v in person_means.values()) / len(people)
    require(between_eigenvalue > within_var > 0, "Interior covariance solution required.")
    chi2 = len(people) * sum((m - grand) ** 2 for m in means.values()) / within_var
    return dict(observations=len(y), participants=len(people), joint_wald_chi2=chi2,
                df=2, p=math.exp(-chi2 / 2))


def validate_independent_ratings(path, out):
    by_person = defaultdict(list)
    for r in read_csv(path):
        if (r["comparisons_target"] == "20" and r["participant_attention_checks_passed"] == "2"
                and r["trial_completion_status"] == "complete" and r["include_in_substantive_analysis"] == "1"):
            by_person[r["participant_id"]].append(r)
    complete = [rs for rs in by_person.values() if len(rs) == 20]
    rows = [r for rs in complete for r in rs]
    matched = [r for r in rows if r["original_review_match_status"] == "clean_exact_match"]
    stats = []
    for aspect in ("detail", "empathy"):
        for requested in ("less", "more", "keep"):
            scores = [int(r[aspect + "_later_minus_earlier"]) for r in matched
                      if r["original_level_of_" + aspect] == requested]
            count = sum((v < 0 if requested == "less" else v > 0 if requested == "more" else abs(v) <= 1)
                        for v in scores)
            stats.append(dict(aspect=aspect, original_text_request=requested, consistent=count,
                              ratings=len(scores), percentage=100 * count / len(scores)))
    write_csv(out / "rater_feedback_agreement.csv", stats)
    return dict(raters=len(complete), comparisons=len(rows), exact_matches=len(matched),
                mean_plausibility=statistics.mean(int(r["plausibility_later"]) for r in rows))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--inputs", type=Path, required=True, help="Directory holding the three reviewer CSV exports.")
    parser.add_argument("--rater-csv", type=Path, help="Separate cleaned questionnaire export.")
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    trials, checked = load_trials(args.inputs)
    distributions(trials, args.output)
    transitions(trials, args.output)
    summary = dict(opportunities=len(trials), shown=sum(r["shown"] for r in trials.values()),
                   exact_history_matches=checked, trust=trust_statistics(trials, args.output))
    if args.rater_csv:
        summary["independent_validation"] = validate_independent_ratings(args.rater_csv, args.output)
    (args.output / "verification.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(summary, indent=2))


if __name__ == "__main__":
    main()
