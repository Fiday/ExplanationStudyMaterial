using UnityEngine;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [System.Serializable]
    [CreateAssetMenu(fileName = "IncidentDefinition", menuName = "Explanations/Incident/IncidentDefinition", order = 4)]
    public class IncidentDefinition : ScriptableObject
    {
        public string incidentId;
        public float triggerTimeSeconds; // or trigger distance/checkpoint
        public string eventType;
        public string description;
    }
}