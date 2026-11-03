using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace ContextStudy.Explanations
{
    public class FunctionRunner : MonoBehaviour
    {
        public List<Function> functions = new();

        [Serializable]
        public struct Function
        {
            public string Name;
            public UnityEvent/*<List<Parameter>>*/ Event;
            //public List<Parameter> Parameters; // Optional: for future extension
        }

        [Serializable]
        public struct Parameter
        {
            public string Name;
            public string Value;
        }
    }
}