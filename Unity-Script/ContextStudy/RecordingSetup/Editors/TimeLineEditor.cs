using System;
using System.Collections.Generic;
using System.Linq;
using ContextStudy.Explanations;
using ContextStudy.RecordingSetup.Helpers;
using ContextStudy.RecordingSetup.Managers;
using ContextStudy.RecordingSetup.Recorders;
using ContextStudy.RecordingSetup.ScriptableObjects;
using DefaultNamespace;
using Unity.VisualScripting;
using UnityEngine;

namespace ContextStudy.RecordingSetup.Editors
{
    public class TimeLineEditor : GlobalAccessible<TimeLineEditor>
    {
        [SerializeField] private List<RecordReplayLoggerBase> targets = new();
        [SerializeField] private GameObject trafficSystem;
        [SerializeField] private string replayFilePath;
        [SerializeField] private ScenePrefabs scenePrefabs;
        [SerializeField] private List<TimelineEntityBase> loggerTimeline = new();

        [SerializeField] private double timelineStartTime;
        [SerializeField] private double timelineEndTime;
        [SerializeField] private double currentTimelineTime;
        private double lastTimelineTime;

        [Header("Inspector Editing")] [SerializeField]
        private int selectedEntityIndex = -1;

        [SerializeField] private bool autoCreateCsvEditor = true;
        [SerializeField] private bool syncCsvEditorToTimelineTime = true;
        [SerializeField] private GameObject csvCurrentEntryPrefab;
        [SerializeField] private GameObject csvMockEntryPrefab;
        private readonly Dictionary<string, TimelineEntityBase> entityByGuid = new();
        private readonly Dictionary<string, RecordReplayLoggerBase> loggerDictionary = new();

        public float stepSize = 0.1f;

        [SerializeField] private List<EditedCsvEntry> editedCsvEntries = new();

        public IReadOnlyList<EditedCsvEntry> EditedEntries => editedCsvEntries;

        public IReadOnlyList<TimelineEntityBase> Entities => loggerTimeline;
        public double TimelineStartTime => timelineStartTime;
        public double TimelineEndTime => timelineEndTime;
        public double CurrentTimelineTime => currentTimelineTime;
        public int SelectedEntityIndex => selectedEntityIndex;

        public TimelineEntityBase SelectedEntity =>
            selectedEntityIndex >= 0 && selectedEntityIndex < loggerTimeline.Count
                ? loggerTimeline[selectedEntityIndex]
                : null;

        public CsvTrajectoryEditor ActiveCsvEditor { get; private set; }

        [Serializable]
        public abstract class TimelineEntityBase
        {
            public bool enabled;
            public GameObject prefab;
            public string name;
            public string guid;
            public string csvPath;
            public GameObject instance;
            public RecordReplayLoggerBase logger;

            public abstract Type StateType { get; }
            public abstract bool IsActiveAtTime(double time);
            public abstract void ApplyStateToInstance(double time);
            public abstract void InitStream();
        }

        [Serializable]
        public class TimelineEntity<T> : TimelineEntityBase where T : Recordable, new()
        {
            public override Type StateType => typeof(T);

            public override bool IsActiveAtTime(double time)
            {
                if (logger is not RecordReplayLogger<T> typedLogger)
                    return false;

                typedLogger._replayStream.TryReadAtTime(time, out T state);
                return state != null;
            }

            public override void ApplyStateToInstance(double time)
            {
                if (logger is not RecordReplayLogger<T> typedLogger)
                    return;

                typedLogger._replayStream.TryReadAtTime(time, out T state);
                if (state != null)
                {
                    if (typedLogger.distinctValuesOnly)
                        typedLogger.ApplyDistinct(state, (float)time);
                    else
                        typedLogger.ApplyInterpolated(state, state, 0);
                }
            }


            public override void InitStream()
            {
                if (logger is not RecordReplayLogger<T> typedLogger)
                {
                    Debug.LogWarning($"Logger for entity {name} is not of expected type.");
                    return;
                }

                if (string.IsNullOrEmpty(csvPath))
                {
                    Debug.LogWarning($"No CSV path specified for entity {name}.");
                    return;
                }

                typedLogger.RelativReplayFilePath = csvPath;
                typedLogger.SetUpReplayStream();
            }
        }

        [Serializable]
        public class EditedCsvEntry
        {
            public string entityGuid;
            public string entityName;
            public string originalCsvPath;
            public string editedCsvPath;
            public bool applied;
            public DateTime savedAt;
        }

        private void Start()
        {
            if (!Application.isPlaying)
                return;

            GameObject car = GameObject.Find("MainCar");
            if (car != null)
                car.GetComponent<Rigidbody>().isKinematic = true;

            if (trafficSystem != null)
                trafficSystem.SetActive(false);

            if (loggerTimeline.Count == 0)
                LoadLoggersFromFile();

            UpdateTimeline(currentTimelineTime);
        }

        private void OnValidate()
        {
            currentTimelineTime = Math.Clamp(currentTimelineTime, timelineStartTime, timelineEndTime);

            /*
            if (Math.Abs(currentTimelineTime - lastTimelineTime) > 0.001)
            {
                lastTimelineTime = currentTimelineTime;
                UpdateTimeline(currentTimelineTime);

                if (syncCsvEditorToTimelineTime && ActiveCsvEditor != null)
                    ActiveCsvEditor.JumpToClosestTime(currentTimelineTime);
            }*/
        }

        public void Reload()
        {
            loggerTimeline.Clear();
            loggerDictionary.Clear();
            entityByGuid.Clear();
            selectedEntityIndex = -1;
            ActiveCsvEditor = null;

            LoadLoggersFromFile();
            UpdateTimeline(currentTimelineTime);
        }

        public void StepTimeline(double delta)
        {
            SetTimelineTime(currentTimelineTime + delta);
        }

        public void SelectEntity(int index)
        {
            if (index < 0 || index >= loggerTimeline.Count)
            {
                selectedEntityIndex = -1;
                ActiveCsvEditor = null;
                return;
            }

            selectedEntityIndex = index;
            EnsureCsvEditorForSelectedEntity();

            if (syncCsvEditorToTimelineTime && ActiveCsvEditor != null)
                ActiveCsvEditor.JumpToClosestTime(currentTimelineTime);
        }

        public bool SelectEntityByGuid(string guid)
        {
            if (string.IsNullOrWhiteSpace(guid))
                return false;

            int index = loggerTimeline.FindIndex(x => x.guid == guid);
            if (index < 0)
                return false;

            SelectEntity(index);
            return true;
        }

        public bool SelectEntityByInstance(GameObject go)
        {
            if (go == null)
                return false;

            int index = loggerTimeline.FindIndex(x => x.instance == go);
            if (index >= 0)
            {
                SelectEntity(index);
                return true;
            }

            index = loggerTimeline.FindIndex(x =>
                x.instance != null &&
                go.transform.IsChildOf(x.instance.transform));

            if (index >= 0)
            {
                SelectEntity(index);
                return true;
            }

            var logger = go.GetComponentInParent<RecordReplayLoggerBase>();
            if (logger != null)
            {
                index = loggerTimeline.FindIndex(x => x.logger == logger);
                if (index >= 0)
                {
                    SelectEntity(index);
                    return true;
                }
            }

            return false;
        }

        public bool SelectEntityByLogger(RecordReplayLoggerBase logger)
        {
            if (logger == null)
                return false;

            int index = loggerTimeline.FindIndex(x => x.logger == logger);
            if (index < 0)
                return false;

            SelectEntity(index);
            return true;
        }

        public void SaveSelectedEntityInPlace()
        {
            if (!Application.isPlaying) return;
            ActiveCsvEditor?.SaveInPlace();
        }

        public void SaveSelectedEntityCopy()
        {
            if (!Application.isPlaying) return;
            ActiveCsvEditor?.SaveCsvCopy();
        }

        public void NextSelectedCsvEntry()
        {
            if (!Application.isPlaying) return;
            ActiveCsvEditor?.NextEntry();
        }

        public void PreviousSelectedCsvEntry()
        {
            if (!Application.isPlaying) return;
            ActiveCsvEditor?.PreviousEntry();
        }

        public void JumpSelectedCsvToTimelineTime()
        {
            if (!Application.isPlaying) return;
            ActiveCsvEditor?.JumpToClosestTime(currentTimelineTime);
        }

        public void SetTimelineTime(double time)
        {
            currentTimelineTime = Math.Clamp(time, timelineStartTime, timelineEndTime);

            if (!Application.isPlaying)
                return;

            lastTimelineTime = currentTimelineTime;
            UpdateTimeline(currentTimelineTime);

            if (syncCsvEditorToTimelineTime && ActiveCsvEditor != null)
                ActiveCsvEditor.JumpToClosestTime(currentTimelineTime);
        }

        public void EnsureCsvEditorForSelectedEntity()
        {
            if (!Application.isPlaying)
            {
                Debug.Log("CsvTrajectoryEditor can only be created in Play Mode.");
                ActiveCsvEditor = null;
                return;
            }


            var entity = SelectedEntity;
            if (entity == null || entity.instance == null || string.IsNullOrWhiteSpace(entity.csvPath))
            {
                ActiveCsvEditor = null;
                return;
            }

            ActiveCsvEditor = entity.instance.GetComponent<CsvTrajectoryEditor>();
            if (ActiveCsvEditor == null)
                ActiveCsvEditor = entity.instance.AddComponent<CsvTrajectoryEditor>();

            // Never use the live scene object as a prefab fallback
            ActiveCsvEditor.currentEntryPrefab = csvCurrentEntryPrefab;
            ActiveCsvEditor.mockEntryPrefab = csvMockEntryPrefab;

            // keep this small
            ActiveCsvEditor.showBefore = 300;
            ActiveCsvEditor.showAfter = 300;

            ActiveCsvEditor.LoadCsvFromPath(entity.csvPath, currentTimelineTime);
        }

        private void UpdateTimeline(double time)
        {
            foreach (var entity in loggerTimeline)
            {
                bool isActive = entity.IsActiveAtTime(time);
                entity.enabled = isActive;

                if (isActive)
                    entity.ApplyStateToInstance(time);

                if (entity.instance != null)
                    entity.instance.SetActive(isActive);
            }
        }

        private void LoadLoggersFromFile()
        {
            FindObjectsByType<RecordReplayLoggerBase>(FindObjectsSortMode.None)
                .ToList()
                .ForEach(AddTarget);

            foreach (var t in targets)
            {
                var id = t.Guid;
                if (string.IsNullOrEmpty(id))
                    id = Guid.NewGuid().ToString();

                if (!loggerDictionary.TryAdd(id, t))
                    Debug.LogWarning($"Duplicate EntityId {id} found for logger {t.name}.");
            }

            var replayfile =
                CsvIO.ReadRows(RecordingManager.Instance.GetStreamingAssetsSessionFolder() + "/Scenario" +
                               SessionManager.Instance.currentScenarioIndex + "/" + replayFilePath);


            if (!replayfile.Any() || string.IsNullOrEmpty(replayFilePath))
            {
                Debug.LogWarning("No entries found.");
                return;
            }

            foreach (var line in replayfile)
            {
                if (line[0].StartsWith("timestamp")) continue;

                if (line[5] == "BOF")
                {
                    timelineStartTime = double.Parse(line[0]);
                    currentTimelineTime = timelineStartTime;
                    continue;
                }

                if (line[5] == "EOF")
                {
                    timelineEndTime = double.Parse(line[0]);
                    break;
                }

                if (line.Length < 6) continue;

                string prefabGuid = line[1];
                string entityGuid = line[2];
                string entityName = line[3];
                string csvPath = line[4];
                string action = line[5];

                GameObject instance = null;

                if (string.IsNullOrEmpty(entityGuid))
                    entityGuid = System.IO.Path.GetFileNameWithoutExtension(csvPath);

                if (!loggerDictionary.ContainsKey(entityGuid))
                {
                    if (string.IsNullOrEmpty(prefabGuid))
                    {
                        Debug.LogWarning($"No prefab guid found for entity {entityGuid}. Skipping entry.");
                        continue;
                    }

                    var prefab = scenePrefabs.GetPrefabById(prefabGuid);
                    if (prefab == null)
                    {
                        Debug.LogWarning($"No prefab found for guid {prefabGuid}. Skipping entry.");
                        continue;
                    }

                    var go = Instantiate(prefab);
                    go.name = entityGuid;

                    var logger = go.GetComponent<RecordReplayLoggerBase>();
                    if (logger == null)
                    {
                        Debug.LogWarning($"No RecordReplayLoggerBase component found on prefab {prefab.name}.");
                        Destroy(go);
                        continue;
                    }

                    instance = go;
                    logger.RelativReplayFilePath = csvPath;
                    loggerDictionary[entityGuid] = logger;
                }
                else
                {
                    instance = loggerDictionary[entityGuid].gameObject;
                }

                if (!entityByGuid.TryGetValue(entityGuid, out var entity))
                {
                    entity = AddLogger(loggerDictionary[entityGuid]);
                    entityByGuid[entityGuid] = entity;
                }

                if (action == "registered")
                {
                    entity.enabled = true;

                    if (!string.IsNullOrEmpty(prefabGuid))
                        entity.prefab = scenePrefabs.GetPrefabById(prefabGuid);

                    entity.name = entityName;
                    entity.guid = entityGuid;
                    entity.csvPath = csvPath;
                    entity.instance = instance;
                }
                else if (action == "unregistered")
                {
                    entity.enabled = false;
                }

                entity.InitStream();
            }
        }

        public TimelineEntityBase AddLogger(RecordReplayLoggerBase logger)
        {
            Type stateType = logger.StateType;
            Type entityType = typeof(TimelineEntity<>).MakeGenericType(stateType);

            var entity = (TimelineEntityBase)Activator.CreateInstance(entityType);
            entity.logger = logger;

            loggerTimeline.Add(entity);
            return entity;
        }

        public void RemoveLogger(RecordReplayLoggerBase logger)
        {
            loggerTimeline.RemoveAll(entry => entry.logger == logger);
        }

        public void AddTarget(RecordReplayLoggerBase logger)
        {
            if (!targets.Contains(logger))
                targets.Add(logger);
        }

        public void RemoveTarget(RecordReplayLoggerBase logger)
        {
            if (targets != null && targets.Contains(logger))
                targets.Remove(logger);
        }


        public void RegisterEditedCsv(string entityGuid, string entityName, string originalCsvPath,
            string editedCsvPath)
        {
            if (string.IsNullOrWhiteSpace(entityGuid) || string.IsNullOrWhiteSpace(editedCsvPath))
                return;

            var existing = editedCsvEntries.Find(x => x.entityGuid == entityGuid);

            if (existing != null)
            {
                existing.entityName = entityName;
                existing.originalCsvPath = originalCsvPath;
                existing.editedCsvPath = editedCsvPath;
                existing.applied = false;
                existing.savedAt = DateTime.Now;
            }
            else
            {
                editedCsvEntries.Add(new EditedCsvEntry
                {
                    entityGuid = entityGuid,
                    entityName = entityName,
                    originalCsvPath = originalCsvPath,
                    editedCsvPath = editedCsvPath,
                    applied = false,
                    savedAt = DateTime.Now
                });
            }
        }

        public void SaveSelectedEntityAsEditedCopy()
        {
            if (!Application.isPlaying)
                return;

            if (ActiveCsvEditor == null || SelectedEntity == null)
                return;

            string sessionFolder = RecordingManager.Instance.GetStreamingAssetsSessionFolder();

            string savedPath = ActiveCsvEditor.SaveWorkingCopy(
                sessionFolder,
                System.IO.Path.GetFileNameWithoutExtension(SelectedEntity.csvPath)
            );

            if (string.IsNullOrWhiteSpace(savedPath))
                return;

            // Convert to relative session path if needed
            string relativePath = MakeRelativeToSessionFolder(savedPath, sessionFolder);

            RegisterEditedCsv(
                SelectedEntity.guid,
                SelectedEntity.name,
                SelectedEntity.csvPath,
                relativePath
            );
        }

        private string MakeRelativeToSessionFolder(string absolutePath, string sessionFolder)
        {
            if (absolutePath.StartsWith(sessionFolder))
            {
                string relative = absolutePath.Substring(sessionFolder.Length).TrimStart('/', '\\');
                return relative.Replace('\\', '/');
            }

            return absolutePath.Replace('\\', '/');
        }

        public void ApplyEditedCsvRegistryChanges()
        {
            if (editedCsvEntries.Count == 0)
            {
                Debug.Log("No edited CSV entries to apply.");
                return;
            }

            double restoreTime = currentTimelineTime;

            string sessionFolder = RecordingManager.Instance.GetStreamingAssetsSessionFolder();
            string registryPath = System.IO.Path.Combine(sessionFolder, replayFilePath);

            var rows = CsvIO.ReadRows(registryPath);
            if (rows == null || rows.Count == 0)
            {
                Debug.LogWarning("Registry file is empty or missing.");
                return;
            }

            foreach (var edit in editedCsvEntries.Where(edit => !edit.applied))
            {
                foreach (var line in rows)
                {
                    if (line == null || line.Length < 6)
                        continue;

                    if (line[0].StartsWith("timestamp") || line[5] == "BOF" || line[5] == "EOF")
                        continue;

                    string entityGuid = line[2];
                    if (string.IsNullOrWhiteSpace(entityGuid))
                        entityGuid = System.IO.Path.GetFileNameWithoutExtension(line[4]);

                    if (entityGuid == edit.entityGuid)
                    {
                        line[4] = edit.originalCsvPath.Replace(System.IO.Path.GetFileName(edit.originalCsvPath),
                            edit.editedCsvPath);
                    }
                }

                edit.applied = true;
            }

            WriteRowsToCsv(registryPath, rows);

            Reload();
            SetTimelineTime(restoreTime);

            if (SelectedEntity != null)
                EnsureCsvEditorForSelectedEntity();

            if (ActiveCsvEditor != null)
                ActiveCsvEditor.JumpToClosestTime(currentTimelineTime);

            Debug.Log("Applied edited CSV registry changes and reloaded timeline.");
        }

        private void WriteRowsToCsv(string path, List<string[]> rows)
        {
            var sb = new System.Text.StringBuilder();

            foreach (var row in rows)
                sb.AppendLine(string.Join(",", row));

            System.IO.File.WriteAllText(path, sb.ToString(), System.Text.Encoding.UTF8);
        }
    }
}