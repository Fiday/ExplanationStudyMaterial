using UnityEngine;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [System.Serializable]
    [CreateAssetMenu(fileName = "CapabilityModel", menuName = "Explanations/CapabilityModel", order = 4)]
    public class CapabilityModel : ScriptableObject
    {
        // Lyons-style transparency / capability limits (keep simple first)
        public string modeSummary; // "L3 conditional automation; cannot see through occlusions"
        public string knownLimitations; // text list
    }
}