using System;
using ContextStudy.RecordingSetup.Managers;
using UnityEngine;

namespace ContextStudy.RecordingSetup.Recorders
{
    public class TrafficLightRecReplay : RecordReplayLogger<TrafficLightRecReplay.TrafficLightState>
    {
        [SerializeField] private GameObject RedLight;
        [SerializeField] private GameObject YellowLight;
        [SerializeField] private GameObject GreenLight;

        private bool _lastRedLightOn;
        private bool _lastYellowLightOn;
        private bool _lastGreenLightOn;

        private TrafficLightState lastState;

        protected override void Start()
        {
            base.Start();
            distinctValuesOnly = true; // only record when a light changes state, no need for interpolation

            header = Recordable.BuildHeader<TrafficLightState>();
        }
        
        public class TrafficLightState : Recordable
        {
            public bool redLightOn;
            public bool yellowLightOn;
            public bool greenLightOn;

            // Override Equals to compare light states
            public override bool Equals(object obj)
            {
                if (obj is TrafficLightState other)
                {
                    return Equals(other);
                }

                return false;
            }

            protected bool Equals(TrafficLightState other)
            {
                return redLightOn == other.redLightOn && yellowLightOn == other.yellowLightOn &&
                       greenLightOn == other.greenLightOn;
            }

            public override int GetHashCode()
            {
                return HashCode.Combine(redLightOn, yellowLightOn, greenLightOn);
            }
        }
        
        protected override void OnReplayStarted()
        {
            // reset to all off at start of replay
            RedLight.SetActive(false);
            YellowLight.SetActive(false);
            GreenLight.SetActive(false);
        }

        protected override void OnReplayStopped()
        {
        }

        // ----- RECORD -----
        protected override TrafficLightState CaptureState()
        {
            TrafficLightState currentState = new TrafficLightState
            {
                timeStamp = TimeGiver.Instance.GetCurrentTime(),
                redLightOn = RedLight.activeSelf,
                yellowLightOn = YellowLight.activeSelf,
                greenLightOn = GreenLight.activeSelf
            };

            if (lastState != null && currentState.Equals(lastState))
            {
                // No change in state, return null to avoid recording duplicate states
                return null;
            }

            lastState = currentState;

            return currentState;
        }

        public override void ApplyInterpolated(TrafficLightState a, TrafficLightState b, float t)
        {
        }

        public override void ApplyDistinct(TrafficLightState a, float t)
        {
            RedLight.SetActive(a.redLightOn);
            YellowLight.SetActive(a.yellowLightOn);
            GreenLight.SetActive(a.greenLightOn);
        }
    }
}