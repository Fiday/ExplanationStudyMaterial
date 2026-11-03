# System prompt versions

`system_prompt_legacy_v3.txt` is byte-for-byte the SYSTEM_PROMPT string extracted from your supplied ReliabilityTester_multi_files_v3.py. It is the default so installing this project does not silently switch the previous tester's prompt.

`system_prompt_study_readable.txt` uses the wording from your original message, with C# concatenation removed, readable newlines and valid JSON-example punctuation/quotes. It is NOT a verified byte-exact copy of what your original study application sent. The older tester had rephrased parts of the supplied prompt. Those are different experimental conditions.

For replication of the study itself, export the actual runtime system prompt from that application, save it as UTF-8, and select it with --system-prompt-file. The project reads its contents without stripping whitespace (an optional UTF-8 BOM is removed), copies it into the run directory and records a SHA-256 hash. It never automatically rewrites it.

Original userPrompt fields are sent as stored in each CSV, including their past-session histories. Do not append another participant's/session's data or the repeated model outputs to them.
