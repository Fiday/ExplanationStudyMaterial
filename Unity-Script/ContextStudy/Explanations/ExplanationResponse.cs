namespace ContextStudy.Explanations
{
    [System.Serializable]
    public class ExplanationResponse
    {
        public string requestId;
        public string incidentId;

        public CoreDataStructures.ExplanationType chosenType;
        public string explanationText;

        // Optional: provide a short “key reason” for UI badges
        public string mainFactor; // "pedestrian crossing", "low visibility", etc.

        // Safety: the backend can add flags
        public bool containsSpeculation;
    }
}