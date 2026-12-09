using System.Linq;
using ContextStudy.RecordingSetup.Managers;
using DefaultNamespace;
using UnityEngine;

namespace ContextStudy.RecordingSetup.Recorders
{
    public class OtherCarRecordReplay : RecordReplayLogger<OtherCarRecordReplay.OtherCarState>
    {
        private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");
        [Header("Refs")] [SerializeField] private Transform carBody;

        [SerializeField] private GameObject blinkerLeft;
        [SerializeField] private GameObject blinkerRight;
        [SerializeField] private GameObject stopLights;
        [SerializeField] private Transform FrontWheelRight;
        [SerializeField] private Transform FrontWheelLeft;
        [SerializeField] private Transform BackWheelRight;
        [SerializeField] private Transform BackWheelLeft;

        [SerializeField] private bool RandomizeColor = true;

        [SerializeField] private bool recordLights = false;

        public class OtherCarState : Recordable
        {
            [CsvName("pos")] public Vector3 position;
            [CsvName("rot")] public Vector3 rotationEuler;

            public bool blinkerLeftOn;
            public bool blinkerRightOn;
            public bool stopLightsOn;

            public float rotationXLF;
            public float rotationXRF;
            public float rotationXLB;
            public float rotationXRB;
            
            public float rotationYFL;
            public float rotationYFR;
        }

        protected override void Start()
        {
            base.Start();

            header = Recordable.BuildHeader<OtherCarState>();
        }

        private void OnEnable()
        {
            if (RandomizeColor && GlobalAccessible<CarSpawnerCostomicationsManager>.Instance.possibleColors is
                    { Count: > 0 })
            {
                Texture2D randomColor = GlobalAccessible<CarSpawnerCostomicationsManager>.Instance.possibleColors[
                    UnityEngine.Random.Range(0,
                        GlobalAccessible<CarSpawnerCostomicationsManager>.Instance.possibleColors.Count)];

                // get child object by name "Plane" and change color of all its renderers and children renderers to the random color

                Transform plane = carBody.GetComponentsInChildren<Renderer>().First(r => r.gameObject.name == "Plane")
                    .transform;
                if (plane)
                {
                    Renderer[] renderers = plane.GetComponentsInChildren<Renderer>();
                    Material material = new Material(renderers[0].material);
                    foreach (var renderer in renderers)
                    {
                        renderer.material = material;
                        if (renderer.material.HasProperty(BaseMap))
                        {
                            renderer.material.SetTexture(BaseMap, randomColor);
                        }
                    }
                }
            }
        }

        protected override void OnReplayStarted()
        {
        }

        protected override void OnReplayStopped()
        {
        }
        

        // ----- RECORD -----
        protected override OtherCarState CaptureState()
        {
            bool blinkerLeftOn = false;
            bool blinkerRightOn = false;
            bool stopLightsOn = false;

            if (recordLights)
            {
                blinkerLeftOn = blinkerLeft.activeSelf;
                blinkerRightOn = blinkerRight.activeSelf;
                stopLightsOn = stopLights.activeSelf;
            }

            return new OtherCarState
            {
                timeStamp = TimeGiver.Instance.GetCurrentTime(),
                position = carBody.position,
                rotationEuler = carBody.rotation.eulerAngles,


                blinkerLeftOn = blinkerLeftOn,
                blinkerRightOn = blinkerRightOn,
                stopLightsOn = stopLightsOn,
                
                rotationXLF = FrontWheelLeft.localEulerAngles.x,
                rotationXRF = FrontWheelRight.localEulerAngles.x,
                rotationXLB = BackWheelLeft.localEulerAngles.x,
                rotationXRB = BackWheelRight.localEulerAngles.x,
                
                rotationYFR = FrontWheelRight.localEulerAngles.y,
                rotationYFL = FrontWheelLeft.localEulerAngles.y,
            };
        }

        // ----- REPLAY APPLY (interpolate) -----
        public override void ApplyInterpolated(OtherCarState a, OtherCarState b, float t)
        {
            if (!carBody) return;

            // don't interpolate position and rotation if distance is too large (e.g. teleport), just snap to the new position to avoid weird lerp artifacts
            if (Vector3.Distance(a.position, b.position) > 5f)
            {
                carBody.position = b.position;
                carBody.rotation = Quaternion.Euler(b.rotationEuler);
            }
            else
            {
                Vector3 pos = Vector3.Lerp(a.position, b.position, t);

                Quaternion q0 = Quaternion.Euler(a.rotationEuler);
                Quaternion q1 = Quaternion.Euler(b.rotationEuler);
                Quaternion rot = Quaternion.Slerp(q0, q1, t);

                carBody.position = pos;
                carBody.rotation = rot;
            }

            if (recordLights)
            {
                blinkerLeft.SetActive(t < 0.5f ? a.blinkerLeftOn : b.blinkerLeftOn);
                blinkerRight.SetActive(t < 0.5f ? a.blinkerRightOn : b.blinkerRightOn);
                stopLights.SetActive(t < 0.5f ? a.stopLightsOn : b.stopLightsOn);
            }
            
            FrontWheelLeft.localEulerAngles = new Vector3(t < 0.5f ? a.rotationXLF : b.rotationXLF, 0 /*t < 0.5f ? a.rotationYFL : b.rotationYFL*/, 0);
            FrontWheelRight.localEulerAngles = new Vector3(t < 0.5f ? a.rotationXRF : b.rotationXRF, 0 /*t < 0.5f ? a.rotationYFR : b.rotationYFR*/, 0);
            BackWheelLeft.localEulerAngles = new Vector3(t < 0.5f ? a.rotationXLB : b.rotationXLB, 0, 0);
            BackWheelRight.localEulerAngles = new Vector3(t < 0.5f ? a.rotationXRB : b.rotationXRB, 0, 0);
        }

        public override void ApplyDistinct(OtherCarState a, float t)
        {
            // Do nothing, since we don't have any distinct events to apply. The replay will just jump to the next state when it reaches its timestamp.
        }
    }
}