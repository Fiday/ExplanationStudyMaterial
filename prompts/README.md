# Generation prompts

The [request builder](../Unity-Script/ContextStudy/Explanations/PromptBuilder.cs) constructs the structured user message. With authorized local study exports, inspect the full `userPrompt` field in `CombinedExplanations.csv` for Session 1 with no feedback and Session 2 with feedback. The anonymous code snapshot excludes individual study records and prompt histories. The demonstration generator contains fictional examples.

[System message from the Unity source](system-from-unity-source.txt) contains the active `systemPrompt` string from [OpenAiConnection.cs](../Unity-Script/ContextStudy/Explanations/OpenAiConnection.cs), with C# literals concatenated and escapes decoded. Wording, spacing and punctuation are preserved, including imperfections in the JSON example. The response parser in [ExplanationOrchestrator.cs](../Unity-Script/ContextStudy/Explanations/ExplanationOrchestrator.cs) expects `input`, `instructions`, `type` and `reasoning`.

For the separate repeated-call tool, see its [prompt versions](../GPTReliabilityTesting/prompts/README.md). The archived user messages are the source for inspecting the stimuli. The current template and Python defaults describe the supplied code versions.
