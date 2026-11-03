# GPT Reliability Testing

A Windows-ready Python project for your Audio/Text decision consistency study. It combines the repeated-call tester, offline original-decision agreement analysis, and the incident/session text exporter.

**This archive contains no API key and makes no API calls during installation, tests, dry runs, analysis, export or the offline demo.** Only `run` without `--dry-run` contacts the API. It tests the Audio/Text decision and returned text fields; it does not synthesize audio files.

## 1. Set up on a new Windows PC

Extract the **whole ZIP** to a normal, writable folder such as `C:\GPTReliabilityTesting`. Do not run it inside the ZIP viewer. Install Python 3.10 or newer if needed (64-bit Python 3.11+ is recommended), including its Python launcher/PATH option.

Double-click **Setup.cmd**. It creates a project-local `.venv`, downloads the OpenAI Python SDK and its dependencies, saves their installed versions in `requirements.installed.txt`, creates an empty local `.env` if absent, and runs the offline regression tests. It does not require activation of a virtual environment or administrator privileges. Internet access is needed for dependency installation.

Alternatively, in PowerShell opened in the extracted folder:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Setup.ps1
```

To use a specific installed Python executable:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Setup.ps1 -PythonExe "C:\Path\To\Python\python.exe"
```

For **analysis/export only**, with Python already installed and no dependency downloads:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\Setup.ps1 -OfflineOnly
```

Do not copy an old computer's `.venv`. On the new PC, let Setup create a new one. `-RecreateVenv` explicitly removes and recreates only this project's `.venv`; your data, configuration and results are not deleted.

Now double-click **Start.cmd** for the menu. The menu provides installation checks, the offline demo, a selection preview, a confirmed live experiment, a config editor and tests. **Run.cmd** provides the same features from PowerShell without activating `.venv`.

## 2. API-key configuration

Offline tasks need no API key. For live tests, reuse a key configured locally or use the secure OpenAI API-key setup shown with this project delivery. Do not paste keys into chat or the Python source.

The runner supports `OPENAI_API_KEY` in the process environment or in the project-local `.env` created from `.env.example`. It also supports `OPENAI_API_KEY_FILE`, pointing to a local file containing one raw key or a single `OPENAI_API_KEY=...` line. Environment variables take priority over `.env`. The application uses the official OpenAI API endpoint, not an implicit `OPENAI_BASE_URL` gateway.

A key stored in `.env` or a key file is **plaintext**: restrict access to that file and do not share it. `.gitignore` excludes local keys, virtual environments, study data and results, but `.gitignore` is not access control. `Run.cmd doctor` checks for a locally configured key without displaying it or contacting the API.

API permissions, model access and available API credits are required for live requests. No credentials or credits are bundled.

## 3. Your CSV input files

Copy the actual study files into:

```text
inputs/expl/
    P_1_s2_explanations.csv
    P_1_s3_explanations.csv
    P_8_s2_explanations.csv
    ...
```

The default search is recursive and matches `*explanations.csv`, so your participant-prefixed filenames work. Subfolders are allowed. Required columns are `userPrompt` (also accepts `UserPrompt`) and `incidentId`. The `type` column is needed for comparison with the study decision: `True` maps to Audio and `False` to Text, as in the earlier tester; explicit `Audio`/`Text` are also accepted. Unknown/missing originals are reported, not guessed.

The CSV parser preserves multiline fields. **The entire stored userPrompt is sent unchanged**, including any embedded previous-session feedback. The project does not reconstruct missing history or join another participant's history onto it.

`m` is the total number of selected **rows across all files**, not rows per file. `n` is the number of repetitions per selected row. `m = 0` selects all eligible rows. Selection is without replacement at the row level; identical prompt text in distinct source rows is not deduplicated. The source-file/source-row identity is retained.

Default `sampling_mode = "file"` means a uniformly selected remaining file, followed by one unused random row from that file. When a file is exhausted it leaves the pool. This is not guaranteed equal quotas per file. `sampling_mode = "row"` samples uniformly across all eligible rows. `seed` controls only this local selection; it is not a model-generation seed.

## 4. Preview, then execute the exact selection

The following selects 50 prompts, with 20 planned calls per prompt (1,000 logical calls), but makes no API requests:

```powershell
.\Run.cmd run --n 20 --m 50 --dry-run --output-dir .\results\experiment_01
```

Inspect `results\experiment_01\selected_prompts.csv`, including source file, original decision and full prompt. Then execute that exact frozen selection:

```powershell
.\Run.cmd run --resume --output-dir .\results\experiment_01
```

Before a large run, perform a one-prompt, one-call live smoke test in its own new directory:

```powershell
.\Run.cmd run --n 1 --m 1 --output-dir .\results\smoke_test
```

Use a different output folder for each new experiment. Existing nonempty result folders are not silently overwritten. Omitting `--output-dir` creates a new timestamped folder under `results`.

To use your existing `expl` folder rather than `inputs/expl`:

```powershell
.\Run.cmd run --input .\expl --file-pattern "*explanations.csv" --n 20 --m 50 --output-dir .\results\experiment_02
```

To replay selected prompts as a **new** experiment (for example, testing a changed prompt/effort condition):

```powershell
.\Run.cmd run --selected-prompts .\results\experiment_01\selected_prompts.csv --n 20 --reasoning-effort medium --output-dir .\results\experiment_medium
```

Replay requires a v4 `selected_prompts.csv` containing full prompt text. Older files contained only lengths; use the original CSVs for those. `--resume` resumes a v4 run and cannot change its frozen experimental settings. Older `raw_runs.csv` files remain supported for analysis and export.

## 5. Configuration and experimental fidelity

Edit `config.json` for defaults. CLI options override those defaults for a new run. A resume uses the run's frozen settings, not a later edited config. Common options are `input`, `n`, `m`, `model`, `seed`, `sampling_mode`, `reasoning_effort`, `max_output_tokens`, and `system_prompt_file`.

The default model is `gpt-5-mini`, with `reasoning_effort = "minimal"`, `temperature = null` and a 3,000-token output cap, matching the previous tester defaults. No model substitution or automatic effort adjustment is performed. Use the exact original study settings when evaluating replication; switching to `medium` is a different experimental condition, not a proven fix for audio bias. Record incomplete responses rather than interpreting them as Audio or Text. The output cap also constrains reasoning tokens for reasoning models.

**Important prompt distinction:** the earlier tester reworded parts of the prompt you supplied. This archive includes:

- `prompts/system_prompt_legacy_v3.txt`: the exact string extracted from the supplied v3 tester; **default**, preserving continuity with that tester.
- `prompts/system_prompt_study_readable.txt`: your original supplied wording with C# string concatenation removed and JSON-example punctuation repaired; not a verified byte-exact runtime study prompt.

For an exact study replication, export the actual runtime system prompt from the study application and pass that UTF-8 text file:

```powershell
.\Run.cmd run --system-prompt-file .\prompts\my_exact_study_prompt.txt --n 20 --m 50 --output-dir .\results\exact_study_prompt
```

Review `prompts/README.md`. Every run copies its system prompt and full selected user prompts, records their SHA-256 hashes, saves the request template and records both requested and returned model identifiers. Original study use of a different API endpoint, JSON mode, schema, model snapshot, context or settings is a potential condition difference. This project uses the Responses API; it does **not** assert equivalence with an unknown original implementation.

`--output-format json-schema` is the default strict structured output. `json-object` and `text` modes are optional experimental conditions; local validation still requires the four string fields and Audio/Text type. Responses are never silently repaired, relabeled or resampled after a parse failure.

### Temperature and model availability

As documented by OpenAI, the older `gpt-5`, `gpt-5-mini` and `gpt-5-nano` models do not support custom temperature. **Do not use the earlier `--temperature 0.7` example** with this model. The project stops before sending requests instead of dropping an unsupported parameter. A value being printed in an old CSV is not proof that the API accepted or applied it.

As checked on 2026-11-03, OpenAI's deprecations documentation lists `gpt-5-mini` and `gpt-5-mini-2025-08-07` for shutdown on **2026-12-11**. Verify availability before planning future collection. The project will surface an API error if unavailable and will never substitute another model silently. The offline analyzer/exporter remains usable.

Official documentation references are in `docs/API_REFERENCES.md`.

## 6. Outputs, durability and resume

Each run directory contains:

```text
selected_prompts.csv                    Full selected prompts and source identifiers
system_prompt.txt                       Exact system text used in this run
request_template.json                   API arguments; placeholder for the userPrompt
run_metadata.json                       Frozen settings, hashes, software/version record
attempts.jsonl                          Append-only attempt journal
raw_runs.csv                            One row per recorded logical attempt
responses/prompt_0001_run_0001.json      Raw response or error details
per_prompt_summary.csv                  Repeatability and agreement per prompt
run_level_confusion_matrix.csv          Original x repeated decision, long format
majority_type_confusion_matrix.csv      Original x majority decision, long format
*_confusion_matrix_wide.csv             The same matrices as tables
per_prompt_majority_vs_original.csv     Compatibility copy of the per-prompt report
overall_summary.json                    Aggregate results and denominators
decision_agreement_summary.json         Compatibility copy of aggregate results
```

Each attempt is written immediately to the journal and CSV and flushed to disk. Ctrl+C is handled, with partial reports where possible. Resume rebuilds the CSV from the journal and skips all already recorded attempts, **including errors and interrupted calls**. It does not keep drawing until `n` successful answers are obtained. That avoids silently conditioning the sample on parse success.

No in-memory conversation is reused between calls. Past-session context comes only from the saved userPrompt, not from other test outputs. SDK automatic retries are disabled by default (`sdk_max_retries = 0`); enabling transport retries may cause additional billed requests beyond `n × m`.

A crash can still occur after the API has processed a request but before the local journal records it. Exactly-once remote billing cannot be guaranteed. Do not run concurrent processes against one output directory. A `.run.lock` prevents concurrent execution; after a hard crash, confirm the old process is stopped before removing a stale lock.

The standard settings stop on the first failure. `--continue-on-error` records individual failures and continues, except fatal configuration/authentication/model-access errors. If a response is incomplete, inspect the saved response and change token limits only in a **new**, documented experiment.

## 7. Offline analysis of existing runs

No rerun or API key is needed:

```powershell
.\Run.cmd analyze --input ".\raw_runs(2).csv" --output-dir .\analysis_results --planned-n 20
```

The older convenience command is also supported:

```powershell
.\.venv\Scripts\python.exe .\analyze_existing_reliability_results.py --output-dir .\consistency_results
```

That reads `consistency_results\raw_runs.csv` and refreshes its derived report files. It never edits the raw input file. Use a separate analysis output folder to preserve old derived reports as well. If planned repeats are not known, omit `--planned-n`: the analyzer does not infer planned sample size from successful responses.

The reports include overall agreement with the original, original Audio -> repeated Audio, original Text -> repeated Text, per-prompt agreement, repeatability, pairwise agreement, entropy in **base-2 bits**, and both run-level and majority confusion matrices. Macro averages and their run-weighted counterparts are separately named. See `docs/METRICS.md` for formulas and denominators.

Ties are labeled `Tie`, not Audio. Prompts without valid runs are labeled `NoValidRuns`. Unknown original types and failed calls are counted but excluded from original-decision agreement denominators. Undefined statistics are blank in CSV and `null` in JSON. Pairwise agreement needs at least two valid runs. An original experimental decision is a reference observation, not established ground truth.

## 8. Export the requested folder hierarchy

The session is **only `s2`, `s3`, etc.** Thus `expl\P_8_s2_explanations.csv` and incident 4 produce folder `4_s2`, never `4_P_8_s2`.

Preview an export:

```powershell
.\Run.cmd export --input ".\raw_runs(2).csv" --output .\output --index-mode sequential-within-folder --only-ok --dry-run
```

Actually export:

```powershell
.\Run.cmd export --input ".\raw_runs(2).csv" --output .\output --index-mode sequential-within-folder --only-ok
```

The structure is:

```text
output/
    4_s2/
        output_input/1.txt
        output_input/2.txt
        output_instructions/1.txt
        output_instructions/2.txt
        output_reasoning/1.txt
        output_reasoning/2.txt
    3_s3/
        ...
    manifest.csv
```

`--index-mode original` (the default if omitted) uses the CSV's `run_index` as the filename. But different participants can have the same incident + session + run index. In your uploaded results these collide. **Sequential numbering is therefore explicitly selected in the commands above:** it assigns 1..N within each incident/session folder, in input CSV record order. Original run indices and participant/source filenames remain in the manifest.

The manifest contains one row per text file, with CSV record number, source file, incident, session, original run index, written file index, output column and relative output path. TXT files are UTF-8, retaining field contents without adding a newline.

The exporter preflights path collisions and existing files before writing. It never lets two CSV records overwrite each other, including when `--overwrite` is supplied. `--overwrite` permits replacement of existing planned output files only; it does not clean old unrelated files. A fresh output folder is preferred. Omit `--only-ok` to export all statuses, including empty output fields from failed calls.

## 9. Included data and offline demo

The archive includes only the files actually supplied in this conversation:

- `examples/explanations.csv`: the single supplied eight-row input example, retaining its full histories.
- `examples/raw_runs_uploaded.csv`: your supplied `raw_runs(2).csv`, unchanged; 1,000 recorded runs across 50 selected prompts.
- `examples/precomputed_analysis/`: recalculated reports from those uploaded results.

**The full 22-file study input collection is not included**, because it was not uploaded here. Copy it from your existing PC into `inputs/expl`. Do not rename the single input example to invent a participant/session identity: its original filename does not encode one.

The examples contain your study text and participant/session identifiers. Treat this archive as private study material, not a public sample repository.

To verify installation without an API key:

```powershell
.\Run.cmd demo
```

It analyzes the included 1,000 results and exports 3,000 TXT files to a new timestamped `demo_output` folder. These are your existing results, not new model outputs. To test prompt selection on the single example:

```powershell
.\Run.cmd run --input .\examples\explanations.csv --n 2 --m 2 --dry-run
```

## 10. Checks and troubleshooting

```powershell
.\Run.cmd doctor
.\Run.cmd test
```

`doctor` reports Python/SDK information and whether a local key exists, but makes no API request. The test suite uses synthetic response objects; it never sends prompts externally.

If no input files are found, check `inputs/expl`, the `*explanations.csv` pattern and your current folder. `Run.cmd` always starts in the project directory; direct Python invocations interpret relative data/output paths relative to the shell's working directory.

If PowerShell blocks a script, invoke Setup using the provided process-scoped `-ExecutionPolicy Bypass` command. You do not need to change a machine-wide execution policy. If dependencies cannot download, check internet/proxy access, or use `-OfflineOnly` for the non-API tools.

If a folder already exists, choose a new folder or use `--resume` for a v4 experiment. Older `raw_runs.csv` files can be analyzed/exported but cannot reconstruct a full interrupted API run because old versions did not save full selected prompts and frozen settings.

The SDK requirement has a compatibility range, not a universal lock file. Setup saves the **actual** installed versions. For dependency-level reproducibility between computers, retain the previous PC's `requirements.installed.txt` and install from it in a compatible new environment. Run metadata records the SDK/Python versions for each execution, including resume sessions.

## Other operating systems

The Python commands work without the Windows launchers:

```bash
python3 -m venv .venv
.venv/bin/python -m pip install -r requirements.txt
.venv/bin/python project.py test
.venv/bin/python project.py demo
.venv/bin/python project.py run --input ./inputs/expl --dry-run
```

Offline commands can also be run directly with Python 3.10+ without installing third-party dependencies.

## Validation of this delivery

See `docs/VALIDATION.md`. Offline Python tests, analysis of your supplied data and content-preserving export were checked in this environment. Windows launchers and a live paid OpenAI API call have **not** been executed here. The dependency-download attempt was blocked by this environment's DNS/network access; installation still requires network access on the new PC.
