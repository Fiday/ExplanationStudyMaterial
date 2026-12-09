# Synthetic demonstration and alternative model fits

For the paper's empirical analyses, including 30-point quadrature and the 24 incident omissions, use the [empirical reproduction guide](../empirical/README.txt). This directory retains the synthetic demonstration and a separate model comparison with 15-point adaptive quadrature. From the repository root, run `python analysis/reproduce.py` for the demonstration. Run `python analysis/reproduce.py --inputs empirical/data --models` for the alternative fits. Package versions for this demonstration are in [requirements.txt](requirements.txt).

| Question | Output and check |
| --- | --- |
| Which presentations were rated? | `provision_and_length.csv` gives 88/88, 71/88 and 68/88 presented opportunities in sessions 1–3. |
| How did detail ratings and length change? | `detail_transitions_1_to_2.csv` and `detail_transitions_2_to_3.csv` include a separate Suppressed category. There are 71 and 65 pairs shown both times. `matched_length.csv` gives mean changes of +15.28 and −2.40 words, with participant-cluster bootstrap intervals. `all_three_presented.csv` restricts the comparison to the same 65 participant–profile combinations. |
| How closely did frequency and detail ratings track each other? | In `frequency_detail.csv`, Less detail occurs in 66/166 Keep-frequency responses and 46/61 Less-or-Never responses. `less_detail_rate_difference.csv` gives the pooled difference and its participant-cluster interval. The adjusted joint frequency test in `likelihood_ratio_tests.csv` has χ²(2) ≈ 12.84. |
| Do context patterns persist after accounting for incidents? | `model_coefficients.csv` compares participant-only and crossed participant/incident models. For frequency in the crossed model, the highway odds ratio is about 3.61 for movement toward Less/Never. The joint criticality test includes the session interactions, χ²(3) ≈ 16.60. The criticality coefficient alone describes session 1. |
| How consistent were repeated provision decisions? | The reliability tool’s offline analysis of the original run log yields 94.3% mean within-prompt majority agreement, 92.1% mean within-prompt pairwise agreement and 69.7% agreement with the original study decision. |

### Inputs and coding

Place three CSVs in the directory supplied to `--inputs`. The analysis fails if a required empirical file is missing.

- `UserDataCombined.csv` supplies the numeric feedback and provision flag for each opportunity.
- `CombinedExplanations.csv` supplies generated text, the incident number and the Boolean provision flag. The join is one-to-one on participant, session, criticality, traffic density and road type.
- `feedback_transition_rows.csv` supplies recorded text labels, earlier incident IDs, context attributes and match status. It supports an independent check of the numeric mapping for exact earlier-incident matches. Session 3 has no subsequent session for this check.

The [synthetic generator](../LLMStudy-Windows-x64/demo_data.py) gives an executable example of these schemas. The historical survey export and repeated-call log are separate inputs for the two companion tools. The [empirical package](../empirical/) supplies the simulator exports, independent ratings, and archived run log.

### Model specification

The three-category cumulative-logit models use session, criticality, traffic density, road type, and session × criticality. The participant model uses 15-point adaptive quadrature. The crossed sensitivity model adds an incident random intercept and uses joint Laplace integration. The adjusted detail model adds frequency as a categorical predictor to the session and three context main effects and includes both random intercepts. Its joint test compares nested models that differ by the two frequency coefficients. See [likelihood and estimation code](ordinal_models.py).

The exploratory tests use unadjusted asymptotic p-values. Coefficient intervals are Wald intervals. The two descriptive bootstrap intervals use 20,000 participant resamples and seed 20261102. Word count measures output length. Transition tables compare different incidents in the same context profile, conditional on presentation for the rated pairs.
