using MotionSystems;
using UnityEngine;

namespace ContextStudy.RecordingSetup.Recorders
{
    public class CarMotionPlayer : MonoBehaviour
    {
        public bool replaying = true;

        // Vehicle body object
        public Rigidbody m_Rigidbody;

        public RCC_CarControllerV4 carController;

        // ForceSeatMI API
        public ForceSeatMI_Unity m_Api;
        public ForceSeatMI_Vehicle m_vehicle;
        public ForceSeatMI_Unity.ExtraParameters m_extraParameters;

        
        public float currentRPM;
        public int currentGearNumber;
        public float currentPitch;
        public float currentRoll;
        public Vector3 currentLinearVelocity;

        private void Start()
        {
            m_Rigidbody = GetComponent<Rigidbody>();
            carController = GetComponent<RCC_CarControllerV4>();

            // ForceSeatMI - BEGIN
            m_Api = new ForceSeatMI_Unity();
            m_vehicle = new ForceSeatMI_Vehicle(m_Rigidbody);
            m_extraParameters = new ForceSeatMI_Unity.ExtraParameters();

            m_Api.SetAppID(""); // If you have dedicated app id, remove ActivateProfile calls from your code
            m_Api.ActivateProfile("SDK - Vehicle Telemetry ACE");
            //m_Api.ActivateProfile("SDK - Vehicle Telemetry ACE - SIM");
            m_Api.SetTelemetryObject(m_vehicle);
            m_Api.Pause(false);
            m_Api.Begin();
            // ForceSeatMI - END

            m_vehicle.SetMaxRpm((uint)carController.maxEngineRPM);
            replaying = true;
        }

        private void OnDestroy()
        {
            // ForceSeatMI - BEGIN
            if (m_Api != null)
            {
                m_Api.End();
            }
            // ForceSeatMI - END
        }


        private void FixedUpdate()
        {
            if (!replaying) return;
            // ForceSeatMI - BEGIN
            if (m_vehicle != null && m_Api != null)
            {
                // Use extra parameters to generate custom effects, for exmp. vibrations. They will NOT be
                // filtered, smoothed or processed in any way.
                m_extraParameters.yaw = 0;
                m_extraParameters.pitch = currentPitch;
                m_extraParameters.roll = currentRoll;

                m_extraParameters.right = 0;
                m_extraParameters.up = 0;
                m_extraParameters.forward = 0;

                // Custom Values
                m_Rigidbody.linearVelocity = currentLinearVelocity;
                m_vehicle.SetRpm((uint)currentRPM);
                m_vehicle.SetGearNumber(currentGearNumber);

                m_Api.AddExtra(m_extraParameters);
                m_Api.SetUserAux(0, 0.0f); // Demo of custom AUX data

                m_Api.FixedUpdate(Time.fixedDeltaTime);
            }
            // ForceSeatMI - END
        }


        public void SetValues(Vector3 linVel, float rpm, int gear, float pitch, float roll)
        {
            currentLinearVelocity = linVel;
            currentRPM = rpm;
            currentGearNumber = gear;
            currentPitch = pitch;
            currentRoll = roll;
        }
    }
}