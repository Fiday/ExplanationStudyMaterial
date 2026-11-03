using ContextStudy.RecordingSetup.Managers;
using Logitech;
using UnityEngine;

namespace ContextStudy.RecordingSetup.Recorders
{
    public class CarRecordReplay : RecordReplayLogger<CarRecordReplay.CarState>
    {
        [Header("Refs")] [SerializeField] private Transform carBody;
        [SerializeField] private InteriorManager interiorManager;

        [Header("Recording")] [SerializeField] private CarMotionController carMotionController;
        [SerializeField] private RCC_CarControllerV4 rccCarController;
        [SerializeField] private RCC_LogitechSteeringWheel logitechSteeringWheel;
        [SerializeField] private SteeringWheelRotation steeringWheelRotation;
        [Header("Replay")] [SerializeField] private CarMotionPlayer carMotionPlayer;


        protected override void Start()
        {
            base.Start();
            header = Recordable.BuildHeader<CarState>();
            rccCarController = GetComponent<RCC_CarControllerV4>();
        }


        public class CarState : Recordable
        {
            [CsvName("pos")] public Vector3 position;

            [CsvName("rot")] public Vector3 rotationEuler;

            [CsvName("steer")] public float steeringAngle;

            [CsvName("linvel")] public Vector3 linearVelocity;

            public string gearString;
            public string speedString;

            public float rpm;
            public int gear;
            public float pitch;
            public float roll;
        }

        protected override CarState CaptureState()
        {
            return new CarState
            {
                timeStamp = TimeGiver.Instance.GetCurrentTime(),
                position = carBody.position,
                rotationEuler = carBody.rotation.eulerAngles,
                steeringAngle = rccCarController.steerInput,
                linearVelocity = carMotionController.currentLinearVelocity,
                rpm = carMotionController.currentRPM,
                gear = carMotionController.currentGearNumber,
                pitch = carMotionController.currentPitch,
                roll = carMotionController.currentRoll
            };
        }

        protected override void OnRecordingStarted()
        {
            if (carMotionController) carMotionController.enabled = true;
        }

        protected override void OnRecordingStopped()
        {
            if (carMotionController) carMotionController.enabled = false;
        }

        protected override void OnReplayStarted()
        {
            if (carMotionPlayer) carMotionPlayer.enabled = true;
            if (steeringWheelRotation) steeringWheelRotation.TakeFromRCC = false;
            if (logitechSteeringWheel) logitechSteeringWheel.overrideFFB = true;
        }

        protected override void OnReplayStopped()
        {
            if (carMotionPlayer) carMotionPlayer.enabled = false;
            if (steeringWheelRotation) steeringWheelRotation.TakeFromRCC = true;
            if (logitechSteeringWheel) logitechSteeringWheel.overrideFFB = false;
        }

        // ----- REPLAY APPLY (interpolate) -----
        public override void ApplyInterpolated(CarState a, CarState b, float t)
        {
            if (!carBody) return;

            var s0 = a;
            var s1 = b;

            Vector3 pos = Vector3.Lerp(s0.position, s1.position, t);

            Quaternion q0 = Quaternion.Euler(s0.rotationEuler);
            Quaternion q1 = Quaternion.Euler(s1.rotationEuler);
            Quaternion rot = Quaternion.Slerp(q0, q1, t);


            // steeris recorded as values from 0 to 360 but we want to interpolate it as if it were from -180 to 180, so we need to convert it before interpolating and convert it back after interpolating.
            
            float steer = Mathf.Lerp(s0.steeringAngle, s1.steeringAngle, t);
            
            

            carBody.position = pos;
            carBody.rotation = rot;

            steeringWheelRotation.steerAngle = steer;
            logitechSteeringWheel.steerInput = steer;

            if (carMotionPlayer)
            {
                Vector3 linVel = Vector3.Lerp(s0.linearVelocity, s1.linearVelocity, t);
                float rpm = Mathf.Lerp(s0.rpm, s1.rpm, t);
                int gear = (t < 0.5f) ? s0.gear : s1.gear;
                float pitch = Mathf.Lerp(s0.pitch, s1.pitch, t);
                float roll = Mathf.Lerp(s0.roll, s1.roll, t);

                carMotionPlayer.SetValues(linVel, rpm, gear, pitch, roll);
            }

            if (interiorManager)
            {
                // calculate speed from position change, since that's what the player would see on the speedometer, rather than using the actual velocity value which might be more accurate but wouldn't match what the player sees.
                double speed = Vector3.Distance(s0.position, s1.position) / (b.timeStamp - a.timeStamp) * 3.6f; // convert from m/s to km/h
                
                if (double.IsNaN(speed) || double.IsInfinity(speed))
                {
                    speed = 0f;
                }
                
                interiorManager.SetSpeedText(speed.ToString("F0") + " <sub>km/h</sub>");
                
                // for gear, we can't really interpolate it since it's a discrete value, so we'll just switch it at the halfway point between the two states.
                interiorManager.SetGearText("D");
                //interiorManager.SetGearText((t < 0.5f) ? s0.gearString : s1.gearString);
            }
        }

        public override void ApplyDistinct(CarState a, float t)
        {
            // Do nothing, since we don't have any distinct events to apply. The replay will just jump to the next state when it reaches its timestamp.
        }
    }
}