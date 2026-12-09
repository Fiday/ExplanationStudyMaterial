using System;
using System.Collections.Generic;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [System.Serializable]
    public class SessionSummary
    {
        public int sessionIndex;
        public string scenarioId;

        public List<IncidentFeedback> incidentFeedbacks = new();

        [Serializable]
        public class IncidentFeedback
        {
            public string incidentId;
            public string IncidentDescription; // For context and analysis
            public ScenarioSetting scenarioSetting;
            public string LevelOfDetailFeedback; // “less/keep/more”
            public string LevelOfEmpathyFeedback; // “less/keep/more”
            public string FrequencyOfUseFeedback; // Keep as is in scenarioSetting like this/ less
        }

        // Well formatted string representation for debugging and analysis
        public override string ToString()
        {
            string result = $"  Session {sessionIndex} | Scenario: {scenarioId}";

            foreach (var feedback in incidentFeedbacks)
            {
                result += $"\n    Incident {feedback.incidentId}\n" +
                          $"    Description: {feedback.IncidentDescription}\n" +
                          $"    {feedback.scenarioSetting}\n" +
                          $"         Feedback:\n" +
                          $"             - Level of Detail Feedback: {feedback.LevelOfDetailFeedback}\n" +
                          $"             - Level of Empathy Feedback: {feedback.LevelOfEmpathyFeedback}\n" +
                          $"             - Frequency of Use Feedback: {feedback.FrequencyOfUseFeedback}\n";
            }

            return result;
        }
    }
}