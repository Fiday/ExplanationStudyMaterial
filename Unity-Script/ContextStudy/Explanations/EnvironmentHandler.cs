using CesiumForUnity;
using UnityEngine;

namespace ContextStudy.Explanations
{
    public class EnvironmentHandler : MonoBehaviour
    {
        Cesium3DTileset tileset;

        private void Start()
        {
            tileset = GetComponentInChildren<Cesium3DTileset>();
        }

        public void ToggleEnvironment()
        {
            if (tileset)
            {
                tileset.gameObject.SetActive(!tileset.gameObject.activeSelf);
            }
        }

        public void RefreshEnvironment()
        {
            if (tileset)
            {
                tileset.RecreateTileset();
            }
        }
    }
}