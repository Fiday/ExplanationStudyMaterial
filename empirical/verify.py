"""Verify the archive manifest, study units, coding and reported estimates."""
import csv
import hashlib
import json
import math
from pathlib import Path

ROOT = Path(__file__).resolve().parent


def rows(path):
    with (ROOT / path).open(encoding="utf-8-sig", newline="") as stream:
        return list(csv.DictReader(stream))


def check(condition, message):
    if not condition:
        raise ValueError(message)


def main():
    manifest = (ROOT / "SHA256SUMS.txt").read_text(encoding="utf-8").splitlines()
    for line in manifest:
        expected, relative = line.split("  ", 1)
        digest = hashlib.sha256((ROOT / relative).read_bytes()).hexdigest()
        check(digest == expected, f"Checksum mismatch: {relative}")
    print(f"Verified the checksums of {len(manifest)} files.")

    prompts = rows("data/CombinedExplanations.csv")
    check(len(prompts) == 264 and all(row["userPrompt"].strip() for row in prompts),
          "Expected a recorded prompt for every incident opportunity.")
    runs = rows("reliability/archived_calls/raw_runs.csv")
    check(len(runs) == 1000 and len({row["prompt_id"] for row in runs}) == 50 and
          len({(row["prompt_id"], row["run_index"]) for row in runs}) == 1000,
          "Incomplete repeated-call archive.")

    summary = json.loads((ROOT / "results/descriptive/verification.json").read_text())
    check((summary["opportunities"], summary["shown"], summary["exact_history_matches"])
          == (264, 227, 158), "Study or history counts differ.")
    check(summary["independent_validation"]["comparisons"] == 280, "Rater cohort differs.")
    counts = {(r["frequency"], r["detail"]): int(r["count"])
              for r in rows("results/descriptive/frequency_detail.csv")}
    check((counts["Keep", "Less"], counts["Less", "Less"], counts["Never", "Less"])
          == (66, 36, 10), "Corrected frequency/detail cross-tabulation differs.")

    trust = json.loads((ROOT / "results/models/trust.json").read_text())
    check(trust["n_observations"] == 33 and
          [round(mean, 2) for mean in trust["session_means"]] == [5.06, 5.02, 5.08] and
          round(trust["p"], 3) == 0.973, "Trust summary differs.")
    tests = {(r["outcome"], r["comparison"]): float(r["chi2"])
             for r in rows("results/models/crossed_tests.csv")}
    check(math.isclose(tests["levelOfDetail", "session"], 20.53, abs_tol=.005) and
          math.isclose(tests["levelOfDetail", "frequency"], 12.84, abs_tol=.005),
          "Crossed-model tests differ.")
    omissions = rows("results/models/incident_omissions.csv")
    check(len(omissions) == 25 and len({r["omitted"] for r in omissions}) == 25 and
          any(r["omitted"] == "none" for r in omissions), "Incomplete deletion analysis.")
    changes = [float(r["criticality_change_pp"]) for r in omissions if r["omitted"] != "none"]
    check((round(min(changes), 1), round(max(changes), 1)) == (22.8, 31.5),
          "Incident-deletion probability differences differ from the manuscript.")
    print("Verified trial and rater counts, corrected feedback labels, trust, and model summaries.")


if __name__ == "__main__":
    main()
