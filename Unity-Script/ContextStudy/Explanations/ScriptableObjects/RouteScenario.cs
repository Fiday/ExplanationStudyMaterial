using UnityEngine;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [CreateAssetMenu(fileName = "RouteScenario", menuName = "Explanations/Incident/RouteScenario", order = 3)]
    public class RouteScenario : ScriptableObject
    {
        public string routeId;
        public IncidentDefinition[] incidents;
    }
}