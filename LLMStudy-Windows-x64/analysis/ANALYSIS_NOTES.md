# Analysis notes

Each exported row is one submitted pairwise comparison by one new human rater.

## Primary variables

- `detail_later_minus_earlier`
- `empathy_later_minus_earlier`

Both range from −3 through +3. Positive values favor the later session; negative values favor the earlier session; zero is a tie.

## Suggested summaries

Report by transition and original requested change:

- mean and median normalized rating
- proportion later > earlier
- proportion tied
- rater-level and pair-level confidence intervals
- inter-rater reliability when a pair has multiple ratings

Because each rater evaluates several pairs and each pair may be evaluated by several raters, a cross-classified mixed-effects model is appropriate for confirmatory analysis:

```text
rating ~ transition * original_feedback + scenario factors
       + (1 | participant_id)
       + (1 | pair_id)
```

Treat the seven-point scale as ordinal for an ordinal mixed model, or justify an approximately continuous treatment for a linear mixed model.

The fields `original_level_of_detail` and `original_level_of_empathy` contain the feedback that was available before the later session. The cleanest directional test is whether human `later_minus_earlier` ratings move in the requested direction:

- original `more`: positive expected
- original `less`: negative expected
- original `keep`: close to zero expected

Rows without a clean previous review should be identified with `original_review_match_status` and excluded or handled explicitly.


## Logic/plausibility outcome (version 1.2)

`plausibility_later` is an absolute 1–7 rating of the later-session output after the rater sees the current incident details, only the exact scenario-matching previous-session incidents and ratings, the generated output/delivery decision, and the LLM reasoning. Generation constraints are not displayed. The score is not affected by A/B randomization.

Use `trial_completion_status` to distinguish fully completed rows from `plausibility_pending` partial rows. Detail and empathy are available as soon as Part 1 is submitted; plausibility is available only after the corresponding Part-2 review.

Because all blinded comparisons are completed before any reasoning is revealed, Part-2 material cannot influence Part-1 detail/empathy ratings. Within Part 2, include `trial_number` in sensitivity analyses to test plausibility-review order effects. The fields `left_matching_previous_feedback_json` and `right_matching_previous_feedback_json` preserve the exact structured history shown for analysis.


## Instructed-response attention checks (version 1.3)

Attention checks are additional Part-1 items and should not be treated as observations of detail, empathy, or plausibility. Filter the main analytic dataset with:

```text
include_in_substantive_analysis == 1
```

Each check records the exact requested choices and whether each dimension was correct. `attention_check_passed` equals 1 only when both Detail and Empathy match exactly. Participant-level fields are repeated on every row:

- `participant_attention_checks_completed`
- `participant_attention_checks_passed`
- `participant_attention_pass_rate`

Specify the exclusion or sensitivity-analysis rule before looking at substantive outcomes. A defensible example is to flag participants who pass fewer than 80% of at least two completed checks, while reporting results both with and without flagged participants. Avoid excluding a participant based on one accidental miss alone unless that rule was preregistered.

## Reported validation cohort

For a study export, run `python analyze_study_export.py PATH_TO_EXPORT --output-dir analysis_results` in this directory. The paper's primary output is `analysis_paper_primary/`. Inclusion requires at least two completed attention checks with at least 80% passed, plus completed detail/empathy comparisons and plausibility ratings reaching each rater's assigned comparison target. The target must be available and positive. The historical export yields 14 raters, 280 substantive ratings and 172 distinct pairs. The earlier-feedback analysis uses 252 exact matches. The all-raters and attention-only outputs are sensitivity analyses and may include partial completions.

The review app starts with an empty local database. Its generated exports contain local session/resume identifiers and should be treated as private.
