using System.Collections;
using System.Collections.ObjectModel;
using UnityEngine;

namespace DefaultNamespace
{
    public static class ExtensionMethods
    {
        public static void WriteString(this GameObject gameObject, string message, float size = 1f,
            Color? color = null)
        {
            
            var textMesh = gameObject.AddComponent<TextMesh>();
            textMesh.text = message;
            textMesh.fontSize = 32;
            textMesh.characterSize = 0.1f * size;
            textMesh.color = color ?? Color.white;
            textMesh.anchor = TextAnchor.MiddleCenter;

        }
    }
}