# Adaptive explanations in a driving simulator

This review snapshot accompanies a three-session study with 11 simulator passengers. At each of eight scripted incidents per drive, the system could present an explanation. Participants rated future explanation frequency, detail and empathic tone after explanations they received. A separate questionnaire asked raters to compare generated explanations and judge their plausibility.

## Where to start

| To inspect | Open |
| --- | --- |
| The participant's VR rating panel and the two questionnaire phases | [Screenshots](screenshots/README.md) |
| The rating buttons and the fields saved to CSV | [Toggle handlers](Unity-Script/ContextStudy/Explanations/ExplanationRatingManager.cs) and [SaveExplanationRating](Unity-Script/ContextStudy/Explanations/SessionManager.cs) |
| The prompts and how past ratings enter a request | [System prompt and request construction](prompts/README.md), [prompt builder](Unity-Script/ContextStudy/Explanations/PromptBuilder.cs) and [history reader](Unity-Script/ContextStudy/Explanations/ScriptableObjects/UserModelHistory.cs) |
| Provision, playback and speech configuration | [Explanation orchestrator](Unity-Script/ContextStudy/Explanations/ExplanationOrchestrator.cs), [chat client](Unity-Script/ContextStudy/Explanations/OpenAiConnection.cs) and [speech request](Unity-Script/Speech/OpenAITTSPlayer.cs) |
| Transitions, changes in length, frequency–detail association and incident sensitivity | [Statistical analysis and expected results](analysis/README.md) |
| The independent rating task | [Windows questionnaire instructions](LLMStudy-Windows-x64/START-HERE.txt) and [questionnaire analysis](LLMStudy-Windows-x64/analysis/ANALYSIS_NOTES.md) |
| The repeated-call experiment | [Reliability tool](GPTReliabilityTesting/README.md) and its offline demonstration |

**The Unity scripts are for source inspection only.** They are excerpts from the simulator. The scenes, Inspector bindings, recordings, motion hardware and full Unity project are outside this snapshot. The VR screenshot documents the visible choices. The scripts show how the named toggles populate the text fields.

## Run the statistical analysis

From this directory, install the [analysis dependencies](analysis/requirements.txt) into a Python 3.12 virtual environment. Then run:

```sh
python -m pip install -r analysis/requirements.txt
python analysis/reproduce.py
python analysis/reproduce.py --inputs /path/to/authorized/exports --models
```

The first analysis command exercises the pipeline on fictional data generated locally. The second refits the ordinal models if you separately hold the three authorized study exports. See the [input contract](analysis/README.md). The empirical study contains 264 opportunities and 227 observed ratings. Suppressed explanations have no preference rating. Matching uses participant, session and the three context attributes. Incident effects use the particular incident within a drive. All participants experienced the same drive order.

## Inspect the two applications

**Questionnaire.** On Windows x64, open `LLMStudy-Windows-x64` and double-click `Start-Study.cmd`. Open `http://127.0.0.1:8000/`. The foreground launcher creates fresh local state and credentials. The review launcher creates fictional inputs for 64 adjacent-session pairs. The historical study had 176 eligible pairs. Phase 1 shows the incident descriptions and explanation texts in blinded A/B order. Phase 2 presents the later output, context, matching feedback and logged justification for a single plausibility judgment. For items marked Audio, the review copy displays the transcript. The original MP3 collection and the original raters' database are not distributed.

**Reliability tool.** In `GPTReliabilityTesting`, run `python project.py test` and `python project.py demo` with Python 3.10 or later. These commands use the standard library. The demo uses four synthetic responses and exercises analysis and text export. The historical run-level CSV is required to reproduce the observed decision rates from 1,000 calls. A live rerun requires separate configuration and sends the selected prompts to the model provider.

## How to read the implementation

- For frequency, numeric values 1, 2 and 3 encode Keep, Less and Never. For detail and empathy they encode Less, Keep and More. The visible left-to-right order in the VR UI is More, Keep, Less. The analysis independently checks recorded earlier text labels against numeric values on exact matches. On the original data this check covered 158 transitions.
- The supplied Unity client selects `gpt-5-mini` and calls `CompleteChatAsync` without an explicit reasoning-effort option. Its system message requests four JSON fields in prose. The later Python reliability tool uses a separate prompt and configurable schema handling. Its default configuration is a demonstration configuration. The archived 1,000-call decision log records `minimal` reasoning effort.
- The supplied Unity speech request specifies `gpt-4o-mini-tts`, voice `marin` and the model-generated speech instruction. The released sources document these implementations. The exact audio-generation build used for the recordings would require collection-time configuration or request logs.
- The original explanation export includes the stored user prompt, text, provision flag, delivery instructions and logged justification. A match between a prior rating and later output describes alignment. The incident itself also changes across sessions, including within a matched context profile.

The generation and playback paths also expect different CSV layouts. The writer records participant and session first and saves a Boolean provision flag. The playback reader searches column 0 for an incident ID and reads column 4 as the playback type. It compares that field with the word Audio for the on-screen notice and calls Boolean.Parse for playback. Reconstructing the original playback requires the corresponding prepared playback files and build. The analysis reads the named columns in the archived generation CSV.
