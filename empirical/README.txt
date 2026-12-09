Offline analysis materials
When to Explain and What to Say: Longitudinal Preferences for Adaptive Explanations in Automated Driving

The simulator export encodes detail and empathy as 1 = Less, 2 = Keep, 3 = More.
Frequency uses 1 = Keep, 2 = Less, 3 = Never. All three labels agree with the
recorded textual feedback in 158 exact matches to earlier incidents. The CSV
preserves the original numbers. The scripts apply the labels during analysis.

The study contains 264 incident opportunities from 11 participants across three
sessions. Participants rated 227 presented explanations. The trust analysis
uses the 33 distinct participant-session scores on a seven-point scale.
Mean trust started high and stayed high across the three sessions (5.06, 5.02
and 5.08). The joint Wald test gave p = .973.

Reproduce the results from this directory using Python 3.12. To
install dependencies into your chosen environment, run the following command.

  python -m pip install -r requirements.txt

Descriptive counts, transitions, frequency-detail associations, lengths, checks
against recorded text, and trust require only the Python standard library.

  python analysis/recalculate.py --inputs data --rater-csv data/llm_pairwise_human_ratings_cleaned.csv --output reproduced/descriptive

The following commands reproduce the additional descriptive bootstrap intervals,
the independent questionnaire analysis, and each set of manuscript models.
The independent questionnaire command writes reproduced/independent-ratings.json.

  python analysis/reproduce.py --inputs data --output reproduced/descriptive-bootstrap
  python analysis/independent_ratings.py
  python analysis/refit.py --run primary --inputs data --output reproduced/models
  python analysis/refit.py --run crossed --inputs data --output reproduced/models
  python analysis/refit.py --run omissions --inputs data --output reproduced/models
  python analysis/refit.py --run trust --inputs data --output reproduced/models

The primary models use 30-point Gauss-Hermite integration over participant
intercepts and include 20- and 40-point robustness checks. The crossed models
include participant and incident random intercepts and use joint Laplace
integration. Larger ordinal codes correspond to greater detail or empathy,
and to Less/Never for frequency. An odds ratio above one represents greater
odds of a higher category. The omission analysis refits the frequency model
with each of the 24 session-specific incidents left out. It calculates the
high-minus-low change in predicted Keep probability in percentage points,
integrating over both random intercepts. The output distinguishes averaging
over all 227 rated rows from averaging over the rows retained in each
omission fit. The range spans the 24 omission estimates.

The frequency margins script uses the study's original participant-model
implementation to compute average category probabilities at each session and
context level. The reported primary model tests are in results/models/.

  python models/frequency_margins.py --data data/UserDataCombined.csv --output-dir reproduced/participant-margins

Reliability materials contain the 1,000 previously recorded calls, the
selection index, the 22 source files for the adaptive sessions, archived
text-similarity results and their analysis script. The recorded reliability
configuration used minimal reasoning effort.

  python reliability/analyze_reliability_content.py --raw-runs reliability/archived_calls/raw_runs.csv --output-dir reproduced/reliability

Decision agreement can also be regenerated offline from the empirical directory.

  python ../GPTReliabilityTesting/project.py analyze --input reliability/archived_calls/raw_runs.csv --output-dir reproduced/decisions --planned-n 20

Inputs and provenance

data/UserDataCombined.csv contains the original simulator observations.
Join the generation data using participantId, sessionIndex, event criticality,
traffic density and road type. Each session repeats the eight factorial
profiles using different concrete incidents. A missing preference on a
suppressed trial has no observed response. STS_mean repeats within each
participant-session.

data/CombinedExplanations.csv includes the archived generated text, incident
identifiers, prompts and playback decisions for all 264 opportunities. For
distribution the responseAudioPath field was omitted and the CSV serialized
without blank leading lines. All remaining cell values are preserved.

data/feedback_transition_rows.csv contains matching keys and recorded earlier
feedback text. Exact matches are identified by reviewMatchStatus. The source
for these three files is the archived participant feedback, generation and
matched-feedback export from the study. The likelihood implementation and
descriptive bootstrap methods come from the original reviewer analysis.

data/llm_pairwise_human_ratings_cleaned.csv contains 428 archived rows across
26 pseudonymous rater IDs. Five additional people completed the questionnaire
to test its functionality. Their pretest records are outside this export and
were excluded from the study analysis. Of the 16 study raters who completed all
20 substantive comparisons, two failed at least one attention check.
The primary cohort contains the 14 raters with 20
substantive completed comparisons and two passed attention checks. This gives
280 ratings from 172 pairs. Signed perceptual changes use the recorded textual
prior-feedback labels. These rows come from the separate questionnaire and
already contain named feedback values. The package uses the earlier sanitized
export, with resume tokens, administrative IDs and audio paths removed.

prompts/ contains complete recorded examples from participant P_1, Session 1
and Session 2, incident 1. The source-derived simulator system instructions
and archived reliability-run system instructions are identified separately.
The schema JSON accompanies the reliability runner. Complete recorded user
prompts are in data/CombinedExplanations.csv.

results/ contains regenerated manuscript outputs. reliability/archived_calls/
and reliability/archived_content_analysis/ preserve the original supporting
artifacts for the separate model-repeatability study. Older notebooks and
outputs with the earlier reversed labels are excluded from this package.

Run python verify.py from this directory to check the file hashes and
the expected response, trust, and model summaries.

This package contains pseudonymous empirical data for offline analysis.
It does not include participant identities, consent records, original speech
recordings or a runnable Unity simulator.
