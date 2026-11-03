using ContextStudy.Explanations.ScriptableObjects;
using UnityEngine;

namespace ContextStudy.Explanations
{
    public static class ConstraintPolicy
    {
        public static PromptConstraints From(UserModel user, ScenarioSetting scenarioSetting)
        {
            var c = new PromptConstraints
            {
                /*targetVerbosity = user.prefs.verbosityPreference,
                targetTechnicality = user.prefs.technicalityPreference,
                targetEmpathy = user.prefs.empathyPreference,*/
                avoidJargon = user.aiLiteracy == CoreDataStructures.AiLiteracyLevel.Low,
                
                includeReassurance = user.needsReassurance == CoreDataStructures.NeedsReassurance.Yes,
                
                // High criticality or high complexity → add contrastive structure
                //includeContrast = env.eventCriticality == CoreDataStructures.EventCriticality.High || env.roadUserComplexity == CoreDataStructures.RoadUserComplexity.High,
                
                maxSentences = 3
                
                // Simple rule: cap sentences tighter for low attentiveness
                //maxSentences = user.attentiveness == CoreDataStructures.AttentivenessLevel.Low ? 2 : 3
            };

            return c;
        }
    }

    public static class CapabilityPolicy
    {
        public static CapabilityModel Current() => ScriptableObject.CreateInstance<CapabilityModel>();
    }
}