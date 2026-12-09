using System;
using System.Collections.Generic;
using ContextStudy;
using ContextStudy.RecordingSetup.Recorders;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class AssignPersistentGuids
{
    [MenuItem("Tools/GUIDs/Assign GUIDs To MyTargetScript In Open Scenes")]
    public static void AssignGuids()
    {
        int assignedCount = 0;
        int duplicateFixedCount = 0;

        HashSet<string> usedGuids = new HashSet<string>();

        // Go through all loaded scenes
        for (int s = 0; s < SceneManager.sceneCount; s++)
        {
            Scene scene = SceneManager.GetSceneAt(s);
            if (!scene.isLoaded)
                continue;

            bool sceneChanged = false;

            GameObject[] rootObjects = scene.GetRootGameObjects();
            foreach (GameObject root in rootObjects)
            {
                RecordReplayLoggerBase[] components = root.GetComponentsInChildren<RecordReplayLoggerBase>(true);

                foreach (RecordReplayLoggerBase component in components)
                {
                    if (component == null)
                        continue;

                    string currentGuid = component.Guid;

                    bool needsNewGuid =
                        string.IsNullOrWhiteSpace(currentGuid) ||
                        usedGuids.Contains(currentGuid);

                    if (needsNewGuid)
                    {
                        if (!string.IsNullOrWhiteSpace(currentGuid) && usedGuids.Contains(currentGuid))
                        {
                            duplicateFixedCount++;
                        }

                        string newGuid = System.Guid.NewGuid().ToString("N");
                        while (usedGuids.Contains(newGuid))
                        {
                            newGuid = System.Guid.NewGuid().ToString("N");
                        }

                        Undo.RecordObject(component, "Assign Persistent GUID");
                        component.SetGuid(newGuid);
                        EditorUtility.SetDirty(component);

                        usedGuids.Add(newGuid);
                        assignedCount++;
                        sceneChanged = true;
                    }
                    else
                    {
                        usedGuids.Add(currentGuid);
                    }
                }
            }

            if (sceneChanged)
            {
                EditorSceneManager.MarkSceneDirty(scene);
            }
        }

        Debug.Log($"GUID assignment complete. Assigned: {assignedCount}, Duplicate fixed: {duplicateFixedCount}");
    }
}