using System;
using UnityEngine;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [Serializable]
    [CreateAssetMenu(fileName = "ExplanationRequest", menuName = "Explanations/ExplanationRequest", order = 1)]
    public class ExplanationRequest : ScriptableObject
    {
        public UserModel user;
        public ScenarioSetting scenarioSetting;
        public IncidentEvent incident;

        public PromptConstraints constraints;
        //public CapabilityModel capabilityModel;

        public CoreDataStructures.ExplanationType[] allowedTypes;
        public string technicalDetails;
    }
}