using UnityEngine;

namespace ContextStudy.Explanations
{
    public static class PromptBuilder
    {
        public static string BuildUserPrompt(ExplanationRequestData r)
        {
            return
                $@"Generate an explanation for this incident.


        Crosscheck what the user has experienced in the past with the incident description and scenario setting, and use that to tailor the explanation to the user.
        THE INITIAL INSTRUCTION ARE AUDIO-BASED, SO IF THE USER INDICATED IN PAST SESSIONS THAT THEY WANT TO KEEP THE FREQUENCY (keep as is in scenario like this)
        IN THIS SCENARIO SETTING, THEN THE EXPLANATION SHOULD BE AUDIO.\n        If they indicated in past sessions that they want to reduce the frequency (less in a scenario like this) in this scenario setting, then think step by step about whether the user would want an explanation in this specific scenario setting, and if so, generate an audio explanation, but if not, generate the text explanation but leave the type as \""\""Text\""\"" and instructions as \""\""DONT SPEAK\""\"".
        Be very conservative with the audio, if the scenario setting is the same as a previous session make sure to exclude it if the user said so.
        Take into account that the user preferences change over time (Put more empathise on the later sessions where it's needed)
        

Scenario setting:
- Traffic density: {r.scenarioSetting.trafficDensity}
- Event criticality: {r.scenarioSetting.eventCriticality}
- Road type: {r.scenarioSetting.roadType}

Incident:
- Type: {r.incident.eventType}
- Description: {r.incident.description}
- Technical details: {r.technicalDetails}

Constraints:
- Max sentences: {r.constraints.maxSentences}
- Avoid jargon: {(r.constraints.avoidJargon ? "yes" : "no")}
- Include reassurance: {(r.constraints.includeReassurance ? "yes" : "no")}
- Include contrast: {(r.constraints.includeContrast ? "yes" : "no")}

If there is no history, stick as close as possible to the Incident description. If there is history, use it to tailor the explanation to the user, but do not contradict the incident description.

{r.user.history}
Return format:

{{
  ""input"": ""The incident explanation, as you would say it to the passenger. Follow the constraints above. Be concise and clear."",
  ""instructions"": ""Instructions in how to speak the explanation (e.g. tone, style, etc.)"",
  ""type"": ""Audio|Text"" // if Audio, the explanation will be converted to speech and played to the user. If Text, it will be shown as text in the UI. Use this if the participant mentioned in past sessions that they dont want explanations in this scenario setting."", 
  ""reasoning"": ""Explain why you used audio here. Audio should ONLY be used if the participant indicated in past sessions that they want explanations in this scenario setting.
}}";
        }
    }
}

/*
Passenger profile:
- Age: {r.user.age}
- Driving experience: {r.user.drivingExperience}
- AI literacy: {r.user.aiLiteracy}
*/
