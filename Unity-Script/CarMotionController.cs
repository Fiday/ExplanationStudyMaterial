using MotionSystems;
using System;
using UnityEngine;

public class CarMotionController : MonoBehaviour
{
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
    
    [Range(0f,1f)]
    public float strengthModifier = 1.0f;

    private void Start()
    {
        m_Rigidbody = GetComponent<Rigidbody>();
        carController = GetComponent<RCC_CarControllerV4>();

        // ForceSeatMI - BEGIN
        m_Api = new ForceSeatMI_Unity();
        m_vehicle = new ForceSeatMI_Vehicle(m_Rigidbody);
        m_extraParameters = new ForceSeatMI_Unity.ExtraParameters();

        m_Api.SetAppID(""); // If you have dedicated app id, remove ActivateProfile calls from your code
        m_Api.ActivateProfile("SDK - Vehicle Telemetry ACE Modified");
        //m_Api.ActivateProfile("SDK - Vehicle Telemetry ACE - SIM");
        m_Api.SetTelemetryObject(m_vehicle);
        m_Api.Pause(false);
        m_Api.Begin();
        // ForceSeatMI - END

        m_vehicle.SetMaxRpm((uint)carController.maxEngineRPM);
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
        
        
        // ForceSeatMI - BEGIN
        if (m_vehicle != null && m_Api != null)
        {
            m_extraParameters.yaw = 0;
            m_extraParameters.pitch = ((float)Math.Sin(Time.fixedTime * MathF.Floor(carController.engineRPM)) *
                                       0.00015f * ((carController.maxEngineRPM - carController.engineRPM) /
                                                   carController.maxEngineRPM)) * strengthModifier;
            m_extraParameters.roll = ((float)Math.Sin(Time.fixedTime * MathF.Floor(carController.engineRPM)) *
                                      0.00015f *
                                      ((carController.maxEngineRPM - carController.engineRPM) /
                                       carController.maxEngineRPM)) * strengthModifier;
            m_extraParameters.right = 0;
            m_extraParameters.up = 0;
            m_extraParameters.forward = 0;

            if (carController.ABSAct && carController.speed > 3.3f)
            {
                m_extraParameters.pitch -= UnityEngine.Random.Range(0.05f, 0.1f);
            }

            SetCurrentSentValues();
            
             //Custom Values
            //m_vehicle.SetRpm((uint)carController.engineRPM);
            //m_vehicle.SetGearNumber(carController.currentGear);
            

            m_Api.AddExtra(m_extraParameters);
            m_Api.SetUserAux(0, 0.0f); // Demo of custom AUX data
            m_Api.FixedUpdate(Time.fixedDeltaTime);
        }
        // ForceSeatMI - END
    }

    public void SetCurrentSentValues()
    {
        currentRPM = carController.engineRPM;
        currentGearNumber = carController.currentGear;
        currentPitch = m_extraParameters.pitch;
        currentRoll = m_extraParameters.roll;
        currentLinearVelocity = m_Rigidbody.linearVelocity;
    }
}