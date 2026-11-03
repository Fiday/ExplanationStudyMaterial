/*#if UNITY_EDITOR
using ContextStudy;
using ContextStudy.RecordingSetup.Editors;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(CsvTrajectoryEditor))]
public class CsvTrajectoryEditorEditor : Editor
{
    private int jumpIndex = 0;

    public override void OnInspectorGUI()
    {
        // Draw the normal inspector first
        DrawDefaultInspector();

        var t = (CsvTrajectoryEditor)target;

        EditorGUILayout.Space(10);
        EditorGUILayout.LabelField("Playback / Edit Controls", EditorStyles.boldLabel);

        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            // Status
            EditorGUILayout.HelpBox(
                string.IsNullOrWhiteSpace(t.Status) ? "No status." : t.Status,
                MessageType.Info
            );

            // Row info
            EditorGUILayout.LabelField("Rows", t.RowCount.ToString());
            EditorGUILayout.LabelField("Current Index", t.CurrentIndex.ToString());

            EditorGUILayout.Space(5);

            // Prev/Next
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Previous", GUILayout.Height(28)))
            {
                Undo.RecordObject(t, "Previous Entry");
                t.PreviousEntry();
            }

            if (GUILayout.Button("Next", GUILayout.Height(28)))
            {
                Undo.RecordObject(t, "Next Entry");
                t.NextEntry();
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(5);

            // Jump to index
            EditorGUILayout.BeginHorizontal();
            jumpIndex = EditorGUILayout.IntField("Jump To (0-based)", jumpIndex);
            using (new EditorGUI.DisabledScope(t.RowCount == 0))
            {
                if (GUILayout.Button("Jump", GUILayout.Width(80)))
                {
                    jumpIndex = Mathf.Clamp(jumpIndex, 0, Mathf.Max(0, t.RowCount - 1));
                    Undo.RecordObject(t, "Jump To Entry");
                    t.JumpToIndex(jumpIndex);
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(5);

            // Save
            if (GUILayout.Button("Save CSV Copy", GUILayout.Height(30)))
            {
                t.SaveCsvCopy();
            }

            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Enter Play Mode to enable controls.", MessageType.Warning);
            }
        }

        // Ensure inspector refreshes while playing (so index updates live)
        if (Application.isPlaying)
            Repaint();
    }
}
#endif*/