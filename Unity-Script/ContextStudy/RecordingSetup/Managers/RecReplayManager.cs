using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using ContextStudy.Explanations;
using ContextStudy.RecordingSetup.Helpers;
using ContextStudy.RecordingSetup.Recorders;
using ContextStudy.RecordingSetup.ScriptableObjects;
using DefaultNamespace;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

namespace ContextStudy.RecordingSetup.Managers
{
    public class RecReplayManager : GlobalAccessible<RecReplayManager>
    {
        [HideInInspector] public bool recordingMode;
        [SerializeField] private List<RecordReplayLoggerBase> targets = new();
        [SerializeField] private GameObject TrafficSystem;

        [SerializeField] private Dictionary<string, RecordReplayLoggerBase> loggerDictionary = new();

        public Image recordingIndicator;
        public Image replayingIndicator;

        [HideInInspector] public bool isRecording;
        [HideInInspector] public bool isReplaying;

        private Coroutine _indicatorCoroutine;

        [SerializeField] private string replayFileName;

        [SerializeField] private ScenePrefabs scenePrefabs;

        [SerializeField] private List<LoggerAction> Loggertimeline = new();

        [SerializeField] private double timelineEndTime;

        List<string[]> replayfile = new();
        [SerializeField] public bool isLoaded = false;
        
        [SerializeField] private float CurrentTimelineTime;

        [Serializable]
        public class LoggerAction
        {
            public double timestamp;
            public GameObject prefab;
            public string name;
            public string guid;
            public string csvPath;
            public Loggeraction action;
        }

        public enum Loggeraction
        {
            spawn,
            destroy,
            none
        }
        

        public IEnumerator PlayLoggerTimeline()
        {
            Dictionary<string, GameObject> spawnedLoggers = new Dictionary<string, GameObject>();

            TimeGiver.Instance.SetTimeScale(0);

            while (Loggertimeline.Count > 0)
            {
                double currentTime = TimeGiver.Instance.GetCurrentTime();

                if (currentTime > timelineEndTime)
                {
                    Debug.Log("Reached end of timeline.");
                    break;
                }

                // get all loggers that should be activated/deactivated at the current time
                int loggersStartedThisFrame = 0;
                var actionsToExecute = Loggertimeline.FindAll(entry => entry.timestamp <= currentTime);
                List<RecordReplayLoggerBase> loggersToReplay = new List<RecordReplayLoggerBase>();
                foreach (var loggerAction in actionsToExecute)
                {
                    switch (loggerAction.action)
                    {
                        case Loggeraction.spawn:
                            var go = Instantiate(loggerAction.prefab);
                            go.name = loggerAction.name;
                            var logger = go.GetComponent<RecordReplayLoggerBase>();


                            logger.RelativReplayFilePath = loggerAction.csvPath;
                            spawnedLoggers[go.name] = go;

                            loggersToReplay.Add(logger);

                            break;
                        case Loggeraction.destroy:
                            if (spawnedLoggers.TryGetValue(loggerAction.name, out var toDestroy))
                            {
                                Destroy(toDestroy);
                                spawnedLoggers.Remove(loggerAction.name);
                            }

                            break;
                        case Loggeraction.none:

                            RecordReplayLoggerBase existingLogger = loggerDictionary[loggerAction.guid];
                            existingLogger.RelativReplayFilePath = loggerAction.csvPath;
                            loggersToReplay.Add(existingLogger);

                            break;
                        default:
                            throw new ArgumentOutOfRangeException();
                    }

                    Loggertimeline.Remove(loggerAction);
                    
                    loggersStartedThisFrame++;
                    
                    if (loggersStartedThisFrame >= 10) // arbitrary number to prevent frame drops, can be adjusted based on performance needs
                    {
                        loggersStartedThisFrame = 0;
                        yield return null; // wait for next frame to start more loggers
                    }
                    
                }
                // start as many loggers as possible before the frame rates drops, if there are too many loggers to start at once, they will be started in the next frames until all loggers for the current time step are started
                
                loggersStartedThisFrame = 0;
                foreach (var logger in loggersToReplay)
                {
                    logger.StartReplay();
                    loggersStartedThisFrame++;
                    
                    if (loggersStartedThisFrame >= 10) // arbitrary number to prevent frame drops, can be adjusted based on performance needs
                    {
                        loggersStartedThisFrame = 0;
                        yield return null; // wait for next frame to start more loggers
                    }
                }

                isLoaded = true;
                StudyStartupUi.Instance.ShowReadySymbol();

                yield return null;
            }
            
            Debug.Log("Finished playing logger timeline.");
        }

        public void AddTarget(RecordReplayLoggerBase logger)
        {
            if (!targets.Contains(logger)) targets.Add(logger);
        }

        public void RemoveTarget(RecordReplayLoggerBase logger)
        {
            if (targets != null)
                if (targets.Contains(logger))
                    targets.Remove(logger);
        }

        private void LoadLoggersFromFile()
        {
            loggerDictionary.Clear();

            foreach (var t in targets)
            {
                var id = t.Guid;

                if (string.IsNullOrEmpty(id))
                {
                    id = Guid.NewGuid().ToString();
                }


                if (!loggerDictionary.TryAdd(id, t))
                {
                    Debug.LogWarning(
                        $"Duplicate EntityId {id} found for logger {t.name}. This may cause issues during replay.");
                }
            }

            replayfile =
                CsvIO.ReadRows(RecordingManager.Instance.GetStreamingAssetsSessionFolder() + "/Scenario" + SessionManager.Instance.currentScenarioIndex + "/" + replayFileName);


            if (!replayfile.Any() ||
                string.IsNullOrEmpty(RecordingManager.Instance.GetStreamingAssetsSessionFolder() + "/" +
                                     replayFileName))
            {
                Debug.LogWarning("No entries found.");
                return;
            }

            foreach (var line in replayfile)
            {
                if (line[0].StartsWith("timestamp")) continue; // skip header

                if (line[5] == "BOF") continue;

                if (line[5] == "EOF") // skip BOF entry
                {
                    timelineEndTime = double.Parse(line[0]);
                    continue;
                }

                if (line.Length < 6) continue;

                var timestamp = double.Parse(line[0]);
                var guid = line[1];

                string entityId = line[2];

                var name = line[3];

                var csvPath = line[4];
                var action = line[5];

                string csvGuidName = System.IO.Path.GetFileNameWithoutExtension(csvPath);

                var loggerAction = new LoggerAction
                {
                    timestamp = timestamp,
                    name = csvGuidName,
                    guid = entityId,
                    csvPath = csvPath
                };

                if (String.IsNullOrEmpty(guid))
                {
                    loggerAction.action = Loggeraction.none;
                    // if guid is empty, we assume it's an existing logger that should be replayed, so we set the name to the entityId which will be used to find the logger in the dictionary during replay
                }
                else
                {
                    var prefab = scenePrefabs.GetPrefabById(guid);
                    loggerAction.prefab = prefab;
                    loggerAction.action = action switch
                    {
                        "registered" => Loggeraction.spawn,
                        "unregistered" => Loggeraction.destroy,
                        _ => Loggeraction.none
                    };
                }


                Loggertimeline.Add(loggerAction);
            }
        }


        public void OnStart()
        {
            TimeGiver.Instance.StartTimer();
            if (_indicatorCoroutine != null) StopCoroutine(_indicatorCoroutine);

            if (recordingMode)
            {
                StartRecorders();
            }
            else
            {
                if (isLoaded)
                {
                    StartReplayers();
                }
            }
        }

        public void OnLoad()
        {
            TimeGiver.Instance.SetTimeScale(0);
            TimeGiver.Instance.StartTimer();
            TrafficSystem.SetActive(false);

            Utils.Utils.RunAfterFramesCoroutine(1,
                () => {
                    LoadLoggersFromFile();
                    StartCoroutine(PlayLoggerTimeline());
                }
            );
        }

        public void OnStop()
        {
            if (recordingMode)
            {
                StopRecorders();
            }
            else
            {
                StopReplayers();
            }

            recordingIndicator.gameObject.SetActive(false);
            replayingIndicator.gameObject.SetActive(false);
        }

        public void StartRecorders()
        {
            Debug.Log("Starting recording...");

            RecordingManager.Instance.StartRecorders();
            foreach (var t in targets) t.StartRecording();
            replayingIndicator.gameObject.SetActive(false);
            _indicatorCoroutine = StartCoroutine(BlinkIndicator(recordingIndicator.gameObject));
            isRecording = true;
        }

        public void StopRecorders()
        {
            Debug.Log("Stopping recording...");
            RecordingManager.Instance.StopRecorders();
            foreach (var t in targets) t.StopRecording();
            if (_indicatorCoroutine != null) StopCoroutine(_indicatorCoroutine);
            recordingIndicator.gameObject.SetActive(false);
            replayingIndicator.gameObject.SetActive(false);
            isRecording = false;
        }

        public void StartReplayers()
        {
            Debug.Log("Starting replay...");
            foreach (var t in targets) t.StartReplay();
            recordingIndicator.gameObject.SetActive(false);
            _indicatorCoroutine = StartCoroutine(BlinkIndicator(replayingIndicator.gameObject));
            isReplaying = true;
            //TimeGiver.Instance.SetTimeScale(1);
        }

        public void StopReplayers()
        {
            Debug.Log("Stopping replay...");
            foreach (var t in targets) t.StopReplay();
            if (_indicatorCoroutine != null) StopCoroutine(_indicatorCoroutine);
            replayingIndicator.gameObject.SetActive(false);
            recordingIndicator.gameObject.SetActive(false);
            isReplaying = false;
        }

        private IEnumerator BlinkIndicator(GameObject indicator)
        {
            while (true)
            {
                indicator.SetActive(!indicator.activeSelf);
                yield return new WaitForSeconds(1f);
            }
        }
    }
}