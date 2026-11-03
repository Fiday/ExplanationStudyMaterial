using System;
using UnityEngine;

namespace ContextStudy.Explanations
{
    public class SpeedZoneSetter : MonoBehaviour
    {
        private RCC_CarControllerV4 carController;
        [SerializeField] bool showColliders = false;

        private void Start()
        {
            carController = FindAnyObjectByType<RCC_CarControllerV4>();
            foreach (MeshRenderer meshRenderer in GetComponentsInChildren<MeshRenderer>())
            {
                if (!showColliders)
                    meshRenderer.enabled = false;
            }
        }

        public void SetSpeedZone(float speed)
        {
            carController.maxspeed = speed;
        }
    }
}