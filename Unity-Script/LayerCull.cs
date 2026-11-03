using UnityEngine;

public class LayerCull : MonoBehaviour
{
    void Start()
    {
        Camera camera = GetComponent<Camera>();
        float[] distances = new float[32];
        distances[LayerMask.NameToLayer("Road")] = 1000.0f; //Road Layer
        distances[LayerMask.NameToLayer("CullEnvironment")] = 1000.0f;
        camera.layerCullDistances = distances;
    }
}
