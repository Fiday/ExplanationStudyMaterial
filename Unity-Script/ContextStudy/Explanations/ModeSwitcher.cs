using System;
using UnityEngine;

namespace ContextStudy.Explanations
{
    public class ModeSwitcher : MonoBehaviour
    {
#if UNITY_EDITOR
        [Range(0, 3)] [SerializeField] private int initialModeIndex = 0;
#else
        [SerializeField] private int initialModeIndex = 0;
#endif
        [SerializeField] private Mode[] modes;

        [Serializable]
        public class Mode
        {
            public string modeName;
            public GameObject[] objectsToActivate;
        }

        private void Awake()
        {
            // Deactivate all objects in all modes at the start
            foreach (var mode in modes)
            {
                foreach (var obj in mode.objectsToActivate)
                {
                    obj.SetActive(false);
                }
            }

            // Activate objects for the initial mode
            if (initialModeIndex >= 0 && initialModeIndex < modes.Length)
            {
                foreach (var obj in modes[initialModeIndex].objectsToActivate)
                {
                    obj.SetActive(true);
                }
            }
        }
    }
}
