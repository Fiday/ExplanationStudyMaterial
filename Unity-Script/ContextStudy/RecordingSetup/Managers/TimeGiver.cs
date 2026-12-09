using DefaultNamespace;
using UnityEngine;

namespace ContextStudy.RecordingSetup.Managers
{
    public class TimeGiver : GlobalAccessible<TimeGiver>
    {
        [Range(0f, 10f)] 
        [SerializeField] private float timeScale = 1f;
        
        [SerializeField] private double startTime;
        [SerializeField] private double stopTime;
        private double pausedTime;

        [SerializeField] private double currentTime;

        [HideInInspector] public bool isPaused;

        private void OnValidate()
        {
            Time.timeScale = timeScale;
        }
        
        public void SetTimeScale(float newTimeScale)
        {
            timeScale = newTimeScale;
            Time.timeScale = timeScale;
        }

        private void Update()
        {
            currentTime = GetCurrentTime();
        }

        public void StartTimer()
        {
            startTime = Now();
        }

        public double GetCurrentTime()
        {
            return Now() - startTime;
        }

        public double GetStartTime()
        {
            return startTime;
        }

        public double GetStopTime()
        {
            return stopTime - startTime;
        }

        public double Now()
        {
            return Time.time;
        }

        public void StopTimer()
        {
            stopTime = Now();
        }
    }
}