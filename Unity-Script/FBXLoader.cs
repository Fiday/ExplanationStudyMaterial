using UnityEngine;

public class FBXLoader : MonoBehaviour
{
    [Tooltip("Path under Resources folder. Example: 'Models' if your FBX are in Assets/Resources/Models")]
    public string resourceFolder = "Models";

    [Tooltip("Optional parent for the instantiated models.")]
    public Transform parent;

    [Tooltip("Distance between spawned models (only for demo layout).")]
    public float spacing = 3f;
    
    public int maxModels = -1;

    void Start()
    {
        // Load all prefabs from the folder
        GameObject[] allPrefabs = Resources.LoadAll<GameObject>(resourceFolder);

        if (allPrefabs == null || allPrefabs.Length == 0)
        {
            Debug.LogWarning($"No FBX models found in Resources/{resourceFolder}");
            return;
        }

        Debug.Log($"Found {allPrefabs.Length} FBX models in Resources/{resourceFolder}");

        // Simple layout: place them in a line
        for (int i = 0; i < ((maxModels == -1) ? allPrefabs.Length : maxModels); i++)
        {
            GameObject prefab = allPrefabs[i];
            Vector3 pos = new Vector3(i * spacing, 0, 0); // spread along X-axis
            GameObject instance = Instantiate(prefab, pos, Quaternion.identity, parent);
            instance.name = prefab.name;
        }
    }
}