using System;
using Gley.TrafficSystem;
using Gley.TrafficSystem.Internal;
using UnityEngine;

namespace ContextStudy.Explanations
{
    public class RotateWheels : MonoBehaviour
    {
        [SerializeField] private Rigidbody vehicleRigidbody;
        [SerializeField] private Wheel[] allWheels;

        private void Start()
        {
            vehicleRigidbody = GetComponent<Rigidbody>();
            VehicleComponent vehicleComponent = GetComponent<VehicleComponent>();
            allWheels = vehicleComponent.allWheels;
        }

        public void RotateWheelPivotDependingOnSpeed(float timeStep)
        {
            float speed = GetCurrentSpeedMS();
            foreach (var t in allWheels)
            {
                t.RotateWheel(speed,timeStep);
            }
        }
        
        public float GetCurrentSpeedMS()
        {
            return vehicleRigidbody.linearVelocity.magnitude;
        }

        private void Update()
        {
            RotateWheelPivotDependingOnSpeed(Time.deltaTime);
        }
    }
}