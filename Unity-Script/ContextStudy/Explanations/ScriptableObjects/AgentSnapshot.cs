using UnityEngine;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [System.Serializable]
    [CreateAssetMenu(fileName = "AgentSnapshot", menuName = "Explanations/Incident/AgentSnapshot", order = 2)]
    public class AgentSnapshot : ScriptableObject
    {
        public string role; // "pedestrian", "vehicle", "cyclist"
        public float distanceM;
        public float relSpeedKmH;
        public string behavior; // "crossing", "cut-in", etc.
    }
}