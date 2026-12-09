using UnityEngine;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [CreateAssetMenu(fileName = "ScenarioSetting", menuName = "Explanations/ScenarioSetting", order = 6)]
    public class ScenarioSetting : ScriptableObject
    {
        public CoreDataStructures.EventCriticality eventCriticality;
        public CoreDataStructures.TrafficDensity trafficDensity;
        public CoreDataStructures.RoadType roadType;
        
            public override string ToString()
            {
                return $"  - Event Criticality: {eventCriticality}\n" +
                    $"      - Traffic Density: {trafficDensity}\n" +
                    $"      - Road Type: {roadType}";
            }
        
    }
    
    
}