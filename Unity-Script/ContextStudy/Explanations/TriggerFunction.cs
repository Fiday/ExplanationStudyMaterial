using System.Collections;
using System.Collections.Generic;
using Gley.TrafficSystem;
using UnityEngine;
using UnityEngine.Events;

namespace ContextStudy.Explanations
{
    public class TriggerFunction : MonoBehaviour
    {
        private IncidentTrigger incidentTrigger;

        [SerializeField] private UnityEvent onPlayerEnter;


        private void Start()
        {
            incidentTrigger = GetComponentInParent<IncidentTrigger>();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.CompareTag("Player"))
            {
                switch (gameObject.name)
                {
                    case "EnterTrigger":
                        incidentTrigger.OnEntryTrigger();
                        break;
                    case "ExitTrigger":
                        incidentTrigger.OnExitTrigger();
                        break;
                    default:
                        onPlayerEnter?.Invoke();
                        break;
                }
            }
        }

        public void SetRoadToGreen()
        {
            API.SetIntersectionRoadToGreen("Blumauerstraße_Bahnhofstraße", 0, true);
        }

        public void EnableobjectFor2Seconds(GameObject obj)
        {
            StartCoroutine(EnableForSeconds(obj, 7));
        }

        public void DisableGameobjectFor15Sec(GameObject obj)
        {
            StartCoroutine(DisableForNSeconds(obj, 15));
        }


        public void DisableGameobjectFor15SecName(string name)
        {
            GameObject obj = GameObject.Find(name);
            
            StartCoroutine(DisableForNSeconds(obj.transform.GetChild(0).gameObject, 45));
        }

        private IEnumerator EnableForSeconds(GameObject o, int i)
        {
            o.SetActive(true);
            yield return new WaitForSeconds(i);
            o.SetActive(false);
        }

        private IEnumerator DisableForNSeconds(GameObject o, int i)
        {
            o.SetActive(false);
            yield return new WaitForSeconds(i);
            o.SetActive(true);
        }

        public void PlayAnimation(Animator animator, string triggerName)
        {
            animator.SetTrigger(triggerName);
        }
    }
}