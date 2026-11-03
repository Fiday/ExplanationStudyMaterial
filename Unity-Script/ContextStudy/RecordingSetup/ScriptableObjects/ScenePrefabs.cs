using System;
using System.Collections.Generic;
using UnityEngine;

namespace ContextStudy.RecordingSetup.ScriptableObjects
{
    [CreateAssetMenu(fileName = "ScenePrefabs", menuName = "Explanations/ScenePrefabs", order = 5)]
    public class ScenePrefabs : ScriptableObject
    {
        public List<PrefabEntry> prefabs;

        [Serializable]
        public class PrefabEntry
        {
            public string prefabId; // Unique identifier for the prefab
            public GameObject prefab;
        }

        public GameObject GetPrefabById(string id)
        {
            var entry = prefabs.Find(p => p.prefabId == id);
            if (entry != null)
            {
                return entry.prefab;
            }

            Debug.LogWarning($"Prefab with ID {id} not found.");
            return null;
        }
    }
}