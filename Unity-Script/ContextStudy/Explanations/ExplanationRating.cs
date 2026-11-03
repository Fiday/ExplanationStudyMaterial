namespace ContextStudy.Explanations
{
    [System.Serializable]
    public class ExplanationRating
    {
        public long unixTimeUtc;
        public string participantId;
        public int sessionIndex;
        public string incidentId;
        public string requestId;

        public string levelOfDetail; // “less/keep/more”
        public string levelOfEmpathy; // “less/keep/more”

        public string frequencyOfUse; // Keep as is in scenarioSetting like this/ less in a scenario like this / never in a scenario like this 
    }
}