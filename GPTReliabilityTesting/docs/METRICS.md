# Metric definitions

All rates are proportions from 0 to 1. In a given prompt, let `a` be the number of successful Audio outputs, `t` the number of successful Text outputs, and `k = a + t`. A successful output has `status = ok` and a valid Audio/Text decision. Error/interrupted attempts are separate observations, not invented binary outputs.

## Per-prompt metrics

| Field | Definition |
|---|---|
| `audio_rate` | `a / k` |
| `text_rate` | `t / k` |
| `majority_rate` | `max(a, t) / k`; a repeatability measure, not original agreement |
| `majority_type` | Audio if `a > t`; Text if `t > a`; Tie if equal with `k > 0`; NoValidRuns if `k = 0` |
| `pairwise_agreement` | `[a(a - 1) + t(t - 1)] / [k(k - 1)]`, for `k >= 2` |
| `binary_entropy_bits` | `-p log2(p) - (1 - p) log2(1 - p)`, where `p = a / k` and zero-probability terms contribute 0 |
| `agreement_with_original_rate` | `a/k` when the original was Audio; `t/k` when the original was Text |
| `majority_matches_original` | 1/0 for a known original and a non-tied majority; undefined for ties/no valid runs/unknown original |
| `error_n` | Number of recorded attempts not counted as valid Audio/Text outcomes |
| `not_attempted_n` | Planned repeats minus recorded attempts, when a planned count is supplied |

`match_original_rate` and `original_decision_repeated_rate` are compatibility aliases for `agreement_with_original_rate`.

Entropy uses **base 2**, measured in **bits**, not nats. It equals 0 for unanimous valid outputs and 1 for a 50/50 split. With only one successful repeat, the empirical entropy is 0, but this is not evidence of robust repeatability. Inspect `ok_n` and the failure count. Pairwise agreement is undefined with fewer than two valid repeats. All rate/entropy fields are undefined with no valid outputs. Undefined values are `null` in JSON and blank in CSV.

The pairwise formula uses two distinct observed runs (sampling without replacement). For 10 Audio and 10 Text outputs it is `180 / 380 ≈ 0.473684`, not `0.5`. It differs from the plug-in quantity `p² + (1-p)²`.

## Aggregate original-decision agreement

`overall_agreement_with_original_rate` pools all valid runs with a known original decision:

```text
(number of valid repeated decisions matching their original)
/ (number of valid repeated decisions with a known original)
```

`original_audio_to_repeated_audio_rate` restricts the denominator to valid repeated runs for prompts originally labeled Audio. `original_text_to_repeated_text_rate` restricts it to prompts originally labeled Text. These are conditional rates, not percentages of the whole dataset.

The run-level confusion matrix has **original type as rows** and **repeated type as columns**. The majority matrix has original type as rows and majority repeated type as columns. The latter includes separate `Tie` and `NoValidRuns` columns. Unknown original labels are excluded from these matrices and counted separately.

`majority_agreement_excluding_ties_rate` uses only known-original prompts with a non-tied valid majority. `majority_agreement_counting_ties_as_nonagreement_rate` adds tied prompts to the denominator, without treating them as matches. Both exclude prompts with no valid outcomes. Reporting the tie count avoids hiding how these denominators differ.

Macro averages give each eligible prompt equal weight. Run-level (micro) averages give each valid run equal weight. They can differ when prompts have different numbers of successful repeats. Both are exposed rather than silently mixing definitions.

## Interpretation and reporting

A prompt can repeatedly produce Audio with entropy 0 and majority rate 1 while its original experimental decision was Text: perfect repeatability, zero agreement with the original. Report both dimensions.

A balanced Audio/Text sample is useful for comparing conditional behavior but does not estimate the study-wide prevalence of audio without appropriate sampling weights. File-first sampling is also not uniform row sampling when files have different numbers of eligible rows.

Repeated responses for one prompt and multiple prompts from one participant are clustered observations. The project reports descriptive statistics; it does not attach a naive independent-binomial confidence interval to all pooled runs. Participant-/prompt-aware inference would require an explicitly chosen sampling/inference design.

The original experimental decision is a single reference observation, not independent ground truth about the passenger's correct preference. Agreement does not by itself demonstrate correctness or preference satisfaction. Similarly, model-written `output_reasoning` is a returned explanation/rationale, not access to internal reasoning or proof that a particular historical cue caused the decision.

The sequential TXT export groups different participants under a shared incident/session folder because that is the requested hierarchy. Do not treat the combined folder as one participant or one unique prompt. The manifest and original `source_file`/`source_row_index` preserve the distinction.
