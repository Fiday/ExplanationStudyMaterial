namespace DefaultNamespace
{
    using System;
    using System.Collections.Generic;
    using UnityEngine;

    /// <summary>
    /// Base for global singletons with dependency-aware initialization.
    /// Dependencies can be assigned in the Inspector by dragging in script references.
    /// </summary>
    public abstract class GlobalAccessible<T> : MonoBehaviour where T : Component
    {
        private static T _instance;
        private static bool _isInitialized;
        private static bool _isInitializing;

        private static readonly List<Action<T>> _pendingCalls = new();

        [SerializeField] private bool dontDestroyOnLoad = false;

        // This is the inspector-facing field
        [Tooltip("Scripts (MonoBehaviours) that must be initialized before this one.")] [SerializeField]
        private List<GlobalAccessible<T>> requiredScripts = new();

        protected virtual void Awake()
        {
            if (dontDestroyOnLoad)
                DontDestroyOnLoad(gameObject);
        }

        protected virtual void OnApplicationQuit()
        {
            if (_instance == this)
            {
                _instance = null;
                _isInitialized = false;
            }
        }

        public static T Instance
        {
            get
            {
                EnsureInitialized();
                return _instance;
            }
        }

        private static void EnsureInitialized()
        {
            if (_isInitialized && _instance) return;
            if (_isInitializing)
                throw new InvalidOperationException(
                    $"Circular initialization detected for {typeof(T).Name}.");

            _isInitializing = true;

            // Ensure dependencies
            foreach (var depType in GetRequiredTypes())
                EnsureDependencyInitialized(depType);

            // Find or create this instance
            if (!_instance)
            {
                _instance = (FindFirstObjectByType(typeof(T)) as T);
                if (!_instance)
                {
                    var go = new GameObject($"(singleton) {typeof(T).Name}");
                    _instance = go.AddComponent<T>();
                }
            }

            _isInitialized = true;
            _isInitializing = false;

            // Flush queued calls
            if (_pendingCalls.Count > 0)
            {
                var calls = _pendingCalls.ToArray();
                _pendingCalls.Clear();
                foreach (var c in calls)
                    try
                    {
                        c?.Invoke(_instance);
                    }
                    catch (Exception ex)
                    {
                        Debug.LogException(ex);
                    }
            }
        }

        public static void CallWhenReady(Action<T> action)
        {
            if (_isInitialized && _instance)
                action?.Invoke(_instance);
            else
                _pendingCalls.Add(action);
        }

        public static void SubscribeWhenReady(Action<T> callback) => CallWhenReady(callback);

        // --- Helpers ----------------------------------------------------------

        private static IEnumerable<Type> GetRequiredTypes()
        {
            // Grab the serialized list from an existing object in the scene, if any
            var existing = (FindFirstObjectByType(typeof(T)) as GlobalAccessible<T>);
            if (!existing || existing.requiredScripts == null)
                yield break;

            foreach (var script in existing.requiredScripts)
            {
                if (!script) continue;
                var type = typeof(T);
                if (typeof(Component).IsAssignableFrom(type))
                    yield return type;
            }
        }

        private static void EnsureDependencyInitialized(Type depType)
        {
            if (depType == null) return;

            var instanceProp = depType.GetProperty("Instance",
                System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static);
            if (instanceProp == null)
            {
                Debug.LogError($"Dependency {depType.Name} has no public static Instance property.");
                return;
            }

            // Touch Instance to trigger its initialization
            _ = instanceProp.GetValue(null);
        }
    }
}