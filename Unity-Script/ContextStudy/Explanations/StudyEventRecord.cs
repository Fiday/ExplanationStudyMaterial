using ContextStudy.Explanations.ScriptableObjects;

namespace ContextStudy.Explanations
{
    [System.Serializable]
    public class StudyEventRecord
    {
        public ExplanationRequest request;
        public ExplanationResponse response;
        public ExplanationRating rating;

        // Store snapshots so analysis doesn’t depend on “current state”
        public UserModel userSnapshotAfterUpdate;
        public long unixTimeUtc;
    }
}