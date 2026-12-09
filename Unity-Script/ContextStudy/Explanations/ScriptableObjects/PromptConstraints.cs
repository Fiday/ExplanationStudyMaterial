using UnityEngine;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [CreateAssetMenu(fileName = "PromptConstraints", menuName = "Explanations/PromptConstraints", order = 3)]
    public class PromptConstraints : ScriptableObject
    {
        public int maxSentences = 3;
        public bool avoidJargon = true;
        public bool includeContrast = false;
        public bool includeReassurance = false;

        public float targetVerbosity;
        public float targetTechnicality;
        public float targetEmpathy;
    }
}