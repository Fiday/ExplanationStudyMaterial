namespace ContextStudy.Explanations.ScriptableObjects
{
    [System.Serializable]
    public class ExplanationPreferences
    {
        [UnityEngine.Range(0f, 1f)] public float levelOfDetailPreference;

        [UnityEngine.Range(0f, 1f)] public float empathyPreference;

        // distribution over explanation types (for analysis + selection)
        public float wCausal = 0.25f;
        public float wContrastive = 0.25f;
        public float wEmpathetic = 0.25f;
        public float wTerse = 0.25f;
    }
}