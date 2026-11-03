using System;
using ContextStudy.Explanations.ScriptableObjects;
using UnityEngine;

namespace ContextStudy.Explanations
{
    public class ExplanationRequestData
    {
        public string requestId = Guid.NewGuid().ToString("N");
        public string participantId;
        public int sessionIndex;
        public string incidentId;
        
        public UserModel user;
        public ScenarioSetting scenarioSetting;
        public IncidentEvent incident;
        public string technicalDetails;

        public PromptConstraints constraints;
        //public CapabilityModel capabilityModel;

        public CoreDataStructures.ExplanationType[] allowedTypes;
    }
}