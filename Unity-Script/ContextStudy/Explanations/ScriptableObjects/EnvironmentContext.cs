using UnityEngine;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [System.Serializable]
    [CreateAssetMenu(fileName = "EnvironmentContext", menuName = "Explanations/EnvironmentContext", order = 2)]
    public class EnvironmentContext : ScriptableObject
    {
        
        public ScenarioSetting scenarioSetting;

        // Optional extras (helpful later)
        public float egoSpeedKmH;
    }
}