using System;
using System.Globalization;
using UnityEngine;

namespace ContextStudy.RecordingSetup.Recorders
{
    public abstract class RecordReplayLoggerBase : TimeSeriesLogger
    {
        public string RelativReplayFilePath;
        public string prefabGuid;

        public CultureInfo culture = CultureInfo.InvariantCulture;

        [SerializeField] private string guid;
        public string Guid => guid;

#if UNITY_EDITOR
        public void SetGuid(string newGuid)
        {
            guid = newGuid;
        }
#endif
        
        public abstract Type StateType { get; }


        public abstract void StartReplay();
        public abstract void StopReplay();
        
    }
}