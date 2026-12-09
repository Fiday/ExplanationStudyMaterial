using System.Collections.Generic;
using System.IO;
using ContextStudy.RecordingSetup.Helpers;
using ContextStudy.RecordingSetup.Recorders;
using DefaultNamespace;
using UnityEngine;

namespace ContextStudy.RecordingSetup.Managers
{
    public class RecordingManager : GlobalAccessible<RecordingManager>
    {
        [Header("Runtime")] [SerializeField] private string recordingRootFolder = "Recordings";
        private string streamingAssetsPath = "recordingRootFolder";

        private float _nextAutoFlush;

        [Header("Settings")] public TimeSeriesSettings Settings;

        public List<TimeSeriesLogger> _loggers = new();

        private List<List<string>> columns = new()
            { new List<string> { "timestamp", "prefabGuid", "entityGuid", "name", "csvPath", "action" } };

        bool overwriteExistingFile = true;

        public void StartRecorders()
        {
            _nextAutoFlush = Time.realtimeSinceStartup + 0.1f;

            TimeGiver.Instance.StartTimer();
        }

        protected override void Awake()
        {
            base.Awake();
            if (!Directory.Exists(GetStreamingAssetsSessionFolder()))
            {
                Directory.CreateDirectory(GetStreamingAssetsSessionFolder());
            }
            
            var FirstRow = new List<string> { TimeGiver.Instance.GetCurrentTime().ToString(), "", "", "RecordingManager", "", "BOF" };
            columns.Add(FirstRow);
            
        }

        public void StopRecorders()
        {
            TimeGiver.Instance.StopTimer();
            FlushAll();
            if (RecReplayManager.Instance && RecReplayManager.Instance.recordingMode)
            {
                SaveAlLRecorders();
            }
        }

        public string GetSessionFolder()
        {
            
            string root = Path.Combine(Application.dataPath, recordingRootFolder);
            return root;
        }
        
        public string GetStreamingAssetsSessionFolder()
        {
            string root = Path.Combine(Application.streamingAssetsPath, recordingRootFolder);
            return root;
        }
        

        public void Register(RecordReplayLoggerBase logger, double timeStamp, string action = "registered")
        {
            if (!_loggers.Contains(logger)) _loggers.Add(logger);

            RecReplayManager.Instance.AddTarget(logger);

            columns.Add(new List<string>
            {
                timeStamp.ToString(), logger.prefabGuid, logger.Guid, logger.LoggerName,
                logger.NameToPath(GetStreamingAssetsSessionFolder()),
                action
            });
        }


        public void Unregister(RecordReplayLoggerBase logger, double timeStamp, string action = "unregistered")
        {
            _loggers.Remove(logger);

            RecReplayManager.Instance.RemoveTarget(logger);

            columns.Add(new List<string>
            {
                timeStamp.ToString(), logger.prefabGuid, logger.Guid, logger.LoggerName,
                logger.NameToPath(GetStreamingAssetsSessionFolder()),
                action
            });
        }

        private void Update()
        {
            if (Time.realtimeSinceStartup >= _nextAutoFlush)
            {
                FlushAll();
                _nextAutoFlush = Time.realtimeSinceStartup + 0.1f;
            }
        }


        public void FlushAll()
        {
            foreach (var logger in _loggers) logger.Flush();
        }

        private void OnApplicationQuit()
        {
            CloseAll();
        }

        public void CloseAll()
        {
            foreach (var logger in _loggers) logger.Close();
        }
        
        public void SaveAlLRecorders()
        {
            string folder = GetStreamingAssetsSessionFolder();
            string path = Path.Combine(folder, "_" + name + "_registry.csv");
            
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            Debug .Log($"Saving registry to: {path}");

            CsvWriter writer = new CsvWriter(path);

            foreach (var row in columns)
            {
                writer.WriteRow(row);
            }
            
            var lastRow = new List<string> { TimeGiver.Instance.GetCurrentTime().ToString(), "", "", "RecordingManager", path, "EOF" };
            // line that indicates end of registry
            writer.WriteRow(lastRow);

            writer.Flush();

            writer.Dispose();
        }
    }
}