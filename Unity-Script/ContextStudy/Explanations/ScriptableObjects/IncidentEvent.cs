using System.Collections.Generic;
using UnityEngine;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [CreateAssetMenu(fileName = "IncidentEvent", menuName = "Explanations/Incident/IncidentEvent", order = 1)]
    public class IncidentEvent : ScriptableObject
    {
        public string incidentId;
        public CoreDataStructures.IncidentEventType eventType;
        public string description;
        
    }
}