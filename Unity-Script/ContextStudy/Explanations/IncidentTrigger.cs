using System;
using System.Collections;
using ContextStudy.Explanations.ScriptableObjects;
using UnityEngine;
using UnityEngine.Events;

namespace ContextStudy.Explanations
{
    public class IncidentTrigger : MonoBehaviour
    {
        public string incidentId;
        public CoreDataStructures.IncidentEventType eventType;
        public string description;
        public string technicalDetails;
        [SerializeField] public ScenarioSetting scenarioSetting;

        [SerializeField] private UnityEvent onIncidentCompleted;
        [SerializeField] private bool triggerOnce = true;
         private bool hasBeenTriggered = false;
        private bool hasBeenTriggeredExit = false;

        [SerializeField] private float triggerDelay = 0f;
        private float triggerTimer = 0f;

        Coroutine triggerCoroutine;

        bool completedTriggered;

        [SerializeField] private bool visualizeColliders;

        private void Start()
        {
            //hasBeenTriggered = true;
            hasBeenTriggeredExit = true;
            onIncidentCompleted.AddListener(() => ExplanationRatingManager.Instance.Show());

            if (visualizeColliders)
            {
                foreach (MeshRenderer meshRenderer in GetComponentsInChildren<MeshRenderer>())
                {
                    meshRenderer.enabled = true;
                }
            }
        }

        private void TriggerIncident(ExplanationRequest req)
        {
            SessionManager.Instance.OnIncidentTriggered(req);
            hasBeenTriggered = true;
        }

        public void OnEntryTrigger()
        {
            if (false && triggerOnce && hasBeenTriggered)
                return;

            Debug.Log("Incident triggered: " + incidentId);
            hasBeenTriggered = true;
            SessionManager.Instance.notTriggeredYet = true;

            ExplanationRequest req = ScriptableObject.CreateInstance<ExplanationRequest>();
            req.user = SessionManager.Instance.currentUser;
            req.scenarioSetting = scenarioSetting;
            req.technicalDetails = technicalDetails;

            IncidentEvent incident = ScriptableObject.CreateInstance<IncidentEvent>();
            incident.incidentId = incidentId;
            incident.eventType = eventType;
            incident.description = description;

            req.incident = incident;
            req.constraints = SessionManager.Instance.constraints;
    
            TriggerIncident(req);
        }

        public void OnExitTrigger()
        {
            if (!hasBeenTriggered || (hasBeenTriggeredExit && triggerOnce)) return;

            hasBeenTriggeredExit = true;
            TriggerIncidentCompleted();
        }

        public void TriggerIncidentCompleted()
        {
            if (!completedTriggered)
            {
                completedTriggered = true;
                onIncidentCompleted?.Invoke();
            }
        }


        private IEnumerator DelayedTrigger(ExplanationRequest req)
        {
            yield return new WaitForSeconds(triggerDelay);
            TriggerIncident(req);
        }
    }
}