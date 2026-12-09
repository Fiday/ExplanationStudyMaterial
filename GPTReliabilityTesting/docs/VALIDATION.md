# Validation of the earlier standalone tool

This page records checks of the original standalone distribution. The demo uses synthetic fixtures. The [empirical archive](../../empirical/reliability/archived_calls/) contains the historical run-level data.

Validated with Python 3.13.5 on Linux. No paid API requests were made.

## Passed

- All 29 offline unittest cases, including agreement/repeatability separation, base-2 entropy, pairwise formulas, ties, missing originals, failures, sampling, Unicode/multiline CSVs, schema response parsing, frozen-selection resume, duplicate rejection, and export collision/preflight behavior.
- Dry-run selection on the supplied eight-row explanations.csv.
- Offline analysis of the supplied raw_runs(2).csv: 1,000 valid recorded runs across 50 prompt identities. Original-decision agreement: 69.70%. Conditional Audio -> Audio: 93.00%; Text -> Text: 46.40%. Tied prompt count: 1.
- Session-only export of all 1,000 rows into 3,000 TXT files. Every exported file was compared against its exact originating CSV field (UTF-8 decoded bytes, including newlines); all matched. The manifest has 3,000 entries, with no collisions.
- Included source CSV files were compared byte-for-byte with the uploaded files; both matched.
- Python source compilation and CLI help/doctor checks.

## Not executed / limits

- Windows .cmd/.ps1 launchers: supplied and reviewed, but no Windows/PowerShell runtime was available for execution here.
- Live OpenAI API calls/account permissions: not tested. Response parsing and resume were exercised with synthetic response objects, not the real SDK/network.
- A clean virtual environment was created, but SDK installation could not finish because the execution environment could not resolve the package index host. The supplied requirement range therefore has not been installation-validated here. Setup on the target PC needs working internet/package-index access unless using OfflineOnly.
- Dependencies are not vendored and Python itself is not bundled. Setup records installed package versions on the target machine.

The test log is in docs/TEST_LOG.txt. Run `Run.cmd test` and a one-call live smoke test on the new PC before starting a large experiment.
