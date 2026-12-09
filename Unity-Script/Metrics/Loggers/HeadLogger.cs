using UnityEngine;

namespace Metrics.Loggers
{
    public class HeadLogger : TimeSeriesLogger
    {
        
        protected override void Start()
        {
            base.Start();
            Columns = new System.Collections.Generic.List<string>
            {
                "timestamp",
                "position_x",
                "position_y",
                "position_z",
                "rotation_x",
                "rotation_y",
                "rotation_z"
            };
            
            StartRecording();
            
        }
        
        protected override void Tick()
        {
            Vector3 headPosition = transform.position;
            Vector3 headRotation = transform.rotation.eulerAngles;
            double ts = TimeSeriesManager.Instance.Now;
    
            LogRow(ts, headPosition.x, headPosition.y, headPosition.z, headRotation.x, headRotation.y, headRotation.z);
            
        }
    }
}