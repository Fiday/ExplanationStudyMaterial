using System;
using System.Collections;
using System.Collections.Generic;
using DefaultNamespace;
using DrivingAgent;
using DrivingAgent.Road;
using UnityEngine;
using UnityEngine.Events;

public class EnvironmentMover : MonoBehaviour
{
    [SerializeField] private Transform playerTransform;

    [Serializable]
    public class EnvironmentObject
    {
        public GameObject go;
        public float distance;
        public float distanceFromLast;
        [Tooltip("Must Be  multiple of 2")] public int numberOfDuplicates;
        public bool mirror;
        public float checkInterval = 1f; // in seconds

        public int indexCurrentLast; //fifo index 

        public Queue<GameObject> duplicates;
        public Transform parent;
        public float timeSinceLastCheck;

        public UnityEvent<RoadSegment> onReposition;
    }

    [SerializeField] List<EnvironmentObject> environmentObjects = new();

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        StartCoroutine(CheckDistanceCoroutine());
    }

    private IEnumerator CheckDistanceCoroutine()
    {
        if (!playerTransform)
        {
            var player = GameObject.FindWithTag("Player");
            if (player)
            {
                playerTransform = player.transform;
            }
            else
            {
                Debug.LogError("Player object with tag 'Player' not found.");
                yield break; // Exit the coroutine if player is not found
            }
        }


        // Initialize duplicates for each environment object
        foreach (var t in environmentObjects)
        {
            t.parent = new GameObject(t.go.name + "_Parent").transform;
            t.parent.SetParent(transform);

            var environmentObject = t;
            environmentObject.duplicates = new Queue<GameObject>();
            for (int i = 0; i < environmentObject.numberOfDuplicates; i++)
            {
                var duplicate = Instantiate(environmentObject.go,
                    environmentObject.go.transform.position + new Vector3(0, 0, i * environmentObject.distance),
                    environmentObject.go.transform.rotation);

                if (environmentObject.mirror && i % 2 == 1)
                {
                    var s = duplicate.transform.localScale;
                    s.z *= -1;
                    duplicate.transform.localScale = s;
                }

                duplicate.transform.parent = environmentObject.parent;

                environmentObject.duplicates.Enqueue(duplicate);
                if (duplicate.TryGetComponent(out RoadSegment roadSegment))
                {
                    GlobalAccessible<RoadManager>.Instance.AddSegment(roadSegment);
                }
            }

            //environmentObject.indexCurrentLast = environmentObject.numberOfDuplicates - 1; 
            Destroy(environmentObject.go); // Remove the original after creating duplicates
        }


        float lastTime = Time.time;

        while (true)
        {
            foreach (var environmentObject in environmentObjects)
            {
                float currentTime = Time.time;
                float elapsedTime = currentTime - lastTime;
                environmentObject.timeSinceLastCheck += elapsedTime;
                if (environmentObject.timeSinceLastCheck >= environmentObject.checkInterval)
                {
                    environmentObject.timeSinceLastCheck = 0f;
                    CheckAndRepositionObjects(environmentObject);
                }

                yield return null;
            }

            lastTime = Time.time;
            yield return new WaitForSeconds(0.05f);
        }
    }

    private void CheckAndRepositionObjects(EnvironmentObject environmentObject)
    {
        if ((playerTransform.position -
             environmentObject.duplicates.Peek().transform.position).magnitude >
            environmentObject.distanceFromLast)
        {
            var e = environmentObject.duplicates.Dequeue();
            e.transform.position = new Vector3(e.transform.position.x,
                e.transform.position.y, e.transform.position.z +
                                        (environmentObject.distance * environmentObject.numberOfDuplicates));

            /*t.indexCurrentLast =

                (environmentObject.indexCurrentLast + 1) % environmentObject.numberOfDuplicates;*/

            if (e.TryGetComponent(out RoadSegment roadSegment))
            {
                roadSegment.Reset();
                GlobalAccessible<RoadManager>.Instance.AddSegment(roadSegment);
            }

            environmentObject.duplicates.Enqueue(e);
        }
    }
}