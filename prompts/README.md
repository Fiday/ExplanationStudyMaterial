# Generation prompts

The [request builder](../Unity-Script/ContextStudy/Explanations/PromptBuilder.cs) constructs the structured user message. The [generation export](../empirical/data/CombinedExplanations.csv) contains all 264 archived user prompts in the `userPrompt` column. [Two recorded examples](../empirical/prompts/) illustrate the first session and a later session with feedback history. The questionnaire demonstration generates fictional examples.

[System message from the Unity source](system-from-unity-source.txt) contains the active `systemPrompt` string from [OpenAiConnection.cs](../Unity-Script/ContextStudy/Explanations/OpenAiConnection.cs), with C# literals concatenated and escapes decoded. Wording, spacing and punctuation are preserved, including imperfections in the JSON example. The response parser in [ExplanationOrchestrator.cs](../Unity-Script/ContextStudy/Explanations/ExplanationOrchestrator.cs) expects `input`, `instructions`, `type` and `reasoning`.

For the separate repeated-call tool, see its [prompt versions](../GPTReliabilityTesting/prompts/README.md). The archived user messages are the source for inspecting the stimuli. The current template and Python defaults describe the supplied code versions.
