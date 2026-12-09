using System;
using UnityEngine;
using UnityEngine.Events;

public class UiController : MonoBehaviour
{
    [SerializeField] private UiElement[] uiElements;

    [SerializeField] private UnityEvent runFunction;

    [Serializable]
    public struct UiElement
    {
        public GameObject element;
        public bool runFunc;
        public UnityEvent runFunction;
        public KeyCode toggleKey;
    }

    private void Update()
    {
        foreach (var uiElement in uiElements)
        {
            if (Input.GetKeyDown(uiElement.toggleKey))
            {
                if (uiElement.runFunc)
                {
                    uiElement.runFunction?.Invoke();
                }
                else
                {
                    uiElement.element?.SetActive(!uiElement.element.activeSelf);
                }
            }
        }
    }
}