#if UNITY_EDITOR
using System;
using ContextStudy.RecordingSetup.Editors;
using ContextStudy.RecordingSetup.Recorders;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(TimeLineEditor))]
public class TimeLineEditorInspector : Editor
{
    private bool _showEntities = true;
    private bool _showCsvEditor = true;

    private string _entityFilter = "";

    private bool _isHandlingSelectionChange;
    private GameObject _lastHandledSelection;
    private Editor _cachedCsvEditorInspector;
    private CsvTrajectoryEditor _cachedCsvEditorTarget;
    private bool _showEdits = true;
    
    private void OnEnable()
    {
        Selection.selectionChanged += OnUnitySelectionChanged;
    }

    private void OnDisable()
    {
        Selection.selectionChanged -= OnUnitySelectionChanged;

        if (_cachedCsvEditorInspector != null)
        {
            DestroyImmediate(_cachedCsvEditorInspector);
            _cachedCsvEditorInspector = null;
            _cachedCsvEditorTarget = null;
        }
    }

    public override void OnInspectorGUI()
    {
        var timeline = (TimeLineEditor)target;
        if (timeline == null)
            return;

        serializedObject.Update();

        DrawDefaultPropertiesExceptRuntimeLists();
        EditorGUILayout.Space(10);

        DrawTimelineControls(timeline);
        EditorGUILayout.Space(10);

        //DrawEntityListToolbar(timeline);
        //DrawEntityList(timeline);
        //EditorGUILayout.Space(10);
        
        DrawEditedFilesSection(timeline);

        DrawSelectedEntityEditor(timeline);

        serializedObject.ApplyModifiedProperties();

        if (GUI.changed)
            EditorUtility.SetDirty(timeline);
    }

    private void OnUnitySelectionChanged()
    {
        if (_isHandlingSelectionChange)
            return;

        var timeline = target as TimeLineEditor;
        if (timeline == null)
            return;

        GameObject selectedGo = Selection.activeGameObject;
        if (selectedGo == null)
            return;
        
        if (selectedGo.name == "CurrentEntry")
            return;

        if (selectedGo == _lastHandledSelection)
            return;

        // ignore selecting the timeline object itself
        if (selectedGo == timeline.gameObject)
            return;
        
        if (selectedGo.GetComponent<Canvas>() != null)
            return;
        

        try
        {
            _isHandlingSelectionChange = true;
            _lastHandledSelection = selectedGo;

            bool matched = timeline.SelectEntityByInstance(selectedGo);
            if (!matched)
            {
                var logger = selectedGo.GetComponentInParent<RecordReplayLoggerBase>();
                if (logger != null)
                    timeline.SelectEntityByLogger(logger);
            }
            
            Repaint();
            EditorUtility.SetDirty(timeline);
        }
        finally
        {
            _isHandlingSelectionChange = false;
        }
    }

    private void DrawDefaultPropertiesExceptRuntimeLists()
    {
        DrawPropertiesExcluding(serializedObject, "m_Script");
    }

    private void DrawTimelineControls(TimeLineEditor timeline)
    {
        EditorGUILayout.LabelField("Timeline Controls", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Reload"))
            {
                Undo.RecordObject(timeline, "Reload Timeline");
                timeline.Reload();
                InvalidateCachedCsvEditor();
                EditorUtility.SetDirty(timeline);
            }

            if (GUILayout.Button("<< " + timeline.stepSize ))
            {
                Undo.RecordObject(timeline, "Step Timeline Back");
                timeline.StepTimeline(-timeline.stepSize);
                EditorUtility.SetDirty(timeline);
            }

            if (GUILayout.Button(timeline.stepSize + " >>"))
            {
                Undo.RecordObject(timeline, "Step Timeline Forward");
                timeline.StepTimeline(timeline.stepSize);
                EditorUtility.SetDirty(timeline);
            }
        }

        double start = timeline.TimelineStartTime;
        double end = timeline.TimelineEndTime;

        if (end > start)
        {
            SerializedProperty timeProp = serializedObject.FindProperty("currentTimelineTime");
            double current = timeProp.doubleValue;

            float newValue = EditorGUILayout.Slider(
                "Current Time",
                (float)current,
                (float)start,
                (float)end
            );

            if (Math.Abs(newValue - current) > 0.0001f)
            {
                Undo.RecordObject(timeline, "Change Timeline Time");
                timeline.SetTimelineTime(newValue);
                EditorUtility.SetDirty(timeline);
            }
        }
    }

    private void DrawEntityListToolbar(TimeLineEditor timeline)
    {
        EditorGUILayout.LabelField("Recorded Entities", EditorStyles.boldLabel);

        using (new EditorGUILayout.HorizontalScope())
        {
            EditorGUILayout.LabelField("Search", GUILayout.Width(50));
            _entityFilter = EditorGUILayout.TextField(_entityFilter);

            if (GUILayout.Button("X", GUILayout.Width(24)))
                _entityFilter = "";
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Select From Current Editor Selection"))
            {
                var go = Selection.activeGameObject;
                if (go != null)
                {
                    Undo.RecordObject(timeline, "Select Entity From Unity Selection");
                    bool matched = timeline.SelectEntityByInstance(go);
                    if (!matched)
                    {
                        var logger = go.GetComponentInParent<RecordReplayLoggerBase>();
                        if (logger != null)
                            timeline.SelectEntityByLogger(logger);
                    }

                    InvalidateCachedCsvEditor();
                    EditorUtility.SetDirty(timeline);
                    Repaint();
                }
            }

            if (timeline.SelectedEntity?.instance != null &&
                GUILayout.Button("Ping Selected Entity"))
            {
                EditorGUIUtility.PingObject(timeline.SelectedEntity.instance);
            }
        }
    }

    private void DrawEntityList(TimeLineEditor timeline)
    {
        _showEntities = EditorGUILayout.Foldout(_showEntities, "Entity List", false);
        if (!_showEntities)
            return;

        var entities = timeline.Entities;
        if (entities == null || entities.Count == 0)
        {
            EditorGUILayout.HelpBox("No entities loaded.", MessageType.Info);
            return;
        }

        string filter = (_entityFilter ?? "").Trim();
        int visibleCount = 0;

        for (int i = 0; i < entities.Count; i++)
        {
            var entity = entities[i];
            if (entity == null || !MatchesFilter(entity, filter))
                continue;

            visibleCount++;

            using (new EditorGUILayout.VerticalScope("box"))
            {
                bool isSelected = i == timeline.SelectedEntityIndex;

                using (new EditorGUILayout.HorizontalScope())
                {
                    GUI.backgroundColor = isSelected ? new Color(0.6f, 1f, 0.6f) : Color.white;

                    if (GUILayout.Button(isSelected ? "Selected" : "Select", GUILayout.Width(80)))
                    {
                        Undo.RecordObject(timeline, "Select Timeline Entity");
                        timeline.SelectEntity(i);
                        InvalidateCachedCsvEditor();
                        EditorUtility.SetDirty(timeline);
                        Repaint();
                    }

                    GUI.backgroundColor = Color.white;

                    EditorGUILayout.LabelField(
                        string.IsNullOrWhiteSpace(entity.name) ? "(unnamed)" : entity.name,
                        EditorStyles.boldLabel
                    );
                }

                EditorGUILayout.LabelField("Guid", string.IsNullOrWhiteSpace(entity.guid) ? "-" : entity.guid);
                EditorGUILayout.LabelField("CSV", string.IsNullOrWhiteSpace(entity.csvPath) ? "-" : entity.csvPath);
                EditorGUILayout.LabelField("Active", entity.enabled ? "Yes" : "No");
                EditorGUILayout.ObjectField("Instance", entity.instance, typeof(GameObject), true);

                using (new EditorGUILayout.HorizontalScope())
                {
                    if (entity.instance != null && GUILayout.Button("Ping"))
                        EditorGUIUtility.PingObject(entity.instance);

                    if (entity.instance != null && GUILayout.Button("Use Current Selection"))
                    {
                        Undo.RecordObject(timeline, "Select Timeline Entity");
                        timeline.SelectEntity(i);
                        InvalidateCachedCsvEditor();
                        EditorUtility.SetDirty(timeline);
                        Repaint();
                    }
                }
            }
        }

        if (visibleCount == 0)
            EditorGUILayout.HelpBox("No entities match the current search.", MessageType.Info);
    }

    private bool MatchesFilter(TimeLineEditor.TimelineEntityBase entity, string filter)
    {
        if (string.IsNullOrWhiteSpace(filter))
            return true;

        return ContainsIgnoreCase(entity.name, filter) ||
               ContainsIgnoreCase(entity.guid, filter) ||
               ContainsIgnoreCase(entity.csvPath, filter) ||
               ContainsIgnoreCase(entity.logger != null ? entity.logger.name : null, filter) ||
               ContainsIgnoreCase(entity.instance != null ? entity.instance.name : null, filter);
    }

    private bool ContainsIgnoreCase(string source, string value)
    {
        return !string.IsNullOrEmpty(source) &&
               source.IndexOf(value, StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void DrawSelectedEntityEditor(TimeLineEditor timeline)
    {
        _showCsvEditor = EditorGUILayout.Foldout(_showCsvEditor, "Selected Entity CSV Editor", true);
        if (!_showCsvEditor)
            return;

        var entity = timeline.SelectedEntity;
        if (entity == null)
        {
            EditorGUILayout.HelpBox("No entity selected.", MessageType.Info);
            return;
        }

        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("CSV editing is only available in Play Mode.", MessageType.Info);
            return;
        }

        if (GUILayout.Button("Ensure CsvTrajectoryEditor"))
        {
            Undo.RecordObject(timeline, "Ensure Csv Editor");
            timeline.EnsureCsvEditorForSelectedEntity();
            InvalidateCachedCsvEditor();
            EditorUtility.SetDirty(timeline);
        }

        var csvEditor = timeline.ActiveCsvEditor;
        if (csvEditor == null)
        {
            EditorGUILayout.HelpBox("CsvTrajectoryEditor has not been created yet.", MessageType.Warning);
            return;
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Prev Row"))
                csvEditor.PreviousEntry();

            if (GUILayout.Button("Next Row"))
                csvEditor.NextEntry();

            if (GUILayout.Button("Jump To Timeline Time"))
                csvEditor.JumpToClosestTime(timeline.CurrentTimelineTime);
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Save Edited Copy"))
                timeline.SaveSelectedEntityAsEditedCopy();

            if (GUILayout.Button("Save Copy"))
                csvEditor.SaveCsvCopy();
        }

        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("CSV Editor Status", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Instance Name", csvEditor.name);
        EditorGUILayout.LabelField(csvEditor.Status);
        EditorGUILayout.IntField("Current CSV Row", csvEditor.CurrentIndex);

        EditorGUILayout.Space(6);
        DrawCachedCsvEditor(csvEditor);
    }
    
    private void DrawCachedCsvEditor(CsvTrajectoryEditor csvEditor)
    {
        if (csvEditor == null)
            return;

        if (_cachedCsvEditorTarget != csvEditor || _cachedCsvEditorInspector == null)
        {
            InvalidateCachedCsvEditor();
            _cachedCsvEditorTarget = csvEditor;
            _cachedCsvEditorInspector = CreateEditor(csvEditor);
        }

        if (_cachedCsvEditorInspector != null)
            _cachedCsvEditorInspector.OnInspectorGUI();
    }

    private void InvalidateCachedCsvEditor()
    {
        if (_cachedCsvEditorInspector != null)
        {
            DestroyImmediate(_cachedCsvEditorInspector);
            _cachedCsvEditorInspector = null;
        }

        _cachedCsvEditorTarget = null;
    }
    
    private void DrawEditedFilesSection(TimeLineEditor timeline)
    {
        _showEdits = EditorGUILayout.Foldout(_showEdits, "Edited CSV Files", true);
        if (!_showEdits)
            return;

        var edits = timeline.EditedEntries;
        if (edits == null || edits.Count == 0)
        {
            EditorGUILayout.HelpBox("No edited files created in this play session.", MessageType.Info);
            return;
        }

        foreach (var edit in edits)
        {
            using (new EditorGUILayout.VerticalScope("box"))
            {
                EditorGUILayout.LabelField(edit.entityName, EditorStyles.boldLabel);
                EditorGUILayout.LabelField("Guid", edit.entityGuid);
                EditorGUILayout.LabelField("Original", edit.originalCsvPath);
                EditorGUILayout.LabelField("Edited", edit.editedCsvPath);
                EditorGUILayout.LabelField("Saved At", edit.savedAt.ToString("G"));
                EditorGUILayout.LabelField("Applied", edit.applied ? "Yes" : "No");
            }
        }

        EditorGUILayout.Space(4);

        GUI.enabled = Application.isPlaying;
        if (GUILayout.Button("Apply All Changes To Registry"))
        {
            timeline.ApplyEditedCsvRegistryChanges();
            EditorUtility.SetDirty(timeline);
        }
        GUI.enabled = true;
    }
}
#endif