using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DefaultNamespace
{
    public class RoadSegmentLoader : MonoBehaviour
    {
        [SerializeField] int x = 0;
        [SerializeField] int y = 0;

        [SerializeField] int chunksize = 100; // size of each segment in world units

        [SerializeField] Transform playerTransform;

        private Dictionary<(int, int), Renderer[]> loadedSegments = new();
        private Dictionary<(int, int), Collider[]> loadedSegmentColliders = new();

        [SerializeField] GameObject SegmentsParent;
        [SerializeField] GameObject CollidersParent;
        
        private int _lastX = int.MinValue;
        private int _lastY = int.MinValue;

        private static readonly (int x, int y)[] WindowOffsets =
        {
            (-1, -1), (-1, 0), (-1, 1),
            (0, -1), (0, 0), (0, 1),
            (1, -1), (1, 0), (1, 1),
        };

        Coroutine loadCoroutine;


        private IEnumerator LoadSegmentsRoutine()
        {
            var wait = new WaitForSeconds(1f);

            while (true)
            {
                int newX = Mathf.FloorToInt(playerTransform.position.x / chunksize);
                int newY = Mathf.FloorToInt(playerTransform.position.z / chunksize);

                if (newX == _lastX && newY == _lastY)
                {
                    yield return wait;
                    continue;
                }

                // First time: just enable current window
                if (_lastX == int.MinValue)
                {
                    EnableWindow(newX, newY);
                    _lastX = newX;
                    _lastY = newY;
                    yield return wait;
                    continue;
                }

                int dx = newX - _lastX;
                int dy = newY - _lastY;

                // If we jumped more than 1 chunk in any direction (teleport / fast travel),
                // just disable old window + enable new window (still constant work).
                if (Mathf.Abs(dx) > 1 || Mathf.Abs(dy) > 1)
                {
                    DisableWindow(_lastX, _lastY);
                    EnableWindow(newX, newY);
                    _lastX = newX;
                    _lastY = newY;
                    yield return wait;
                    continue;
                }

                // Small move: toggle only delta edges.
                // Horizontal movement: entering/leaving columns
                if (dx != 0)
                {
                    int enterColX = newX + (dx > 0 ? 1 : -1); // new right col if dx>0 else new left col
                    int leaveColX = _lastX + (dx > 0 ? -1 : 1); // old left col if dx>0 else old right col

                    // rows y-1..y+1 for entering/leaving
                    ToggleChunk(enterColX, newY - 1, true);
                    ToggleChunk(enterColX, newY, true);
                    ToggleChunk(enterColX, newY + 1, true);

                    ToggleChunk(leaveColX, _lastY - 1, false);
                    ToggleChunk(leaveColX, _lastY, false);
                    ToggleChunk(leaveColX, _lastY + 1, false);
                }

                // Vertical movement: entering/leaving rows
                if (dy != 0)
                {
                    int enterRowY = newY + (dy > 0 ? 1 : -1); // new top row if dy>0 else new bottom row
                    int leaveRowY = _lastY + (dy > 0 ? -1 : 1); // old bottom row if dy>0 else old top row

                    ToggleChunk(newX - 1, enterRowY, true);
                    ToggleChunk(newX, enterRowY, true);
                    ToggleChunk(newX + 1, enterRowY, true);

                    ToggleChunk(_lastX - 1, leaveRowY, false);
                    ToggleChunk(_lastX, leaveRowY, false);
                    ToggleChunk(_lastX + 1, leaveRowY, false);
                }

                _lastX = newX;
                _lastY = newY;
                yield return wait;
            }
        }

        private void EnableWindow(int cx, int cy)
        {
            for (int i = 0; i < WindowOffsets.Length; i++)
                ToggleChunk(cx + WindowOffsets[i].x, cy + WindowOffsets[i].y, true);
        }

        private void DisableWindow(int cx, int cy)
        {
            for (int i = 0; i < WindowOffsets.Length; i++)
                ToggleChunk(cx + WindowOffsets[i].x, cy + WindowOffsets[i].y, false);
        }

        private void ToggleChunk(int cx, int cy, bool enabled)
        {
            var key = (cx, cy);

            if (loadedSegments.TryGetValue(key, out var renderers))
                for (int i = 0; i < renderers.Length; i++)
                    renderers[i].enabled = enabled;

            if (loadedSegmentColliders.TryGetValue(key, out var colliders))
                for (int i = 0; i < colliders.Length; i++)
                    colliders[i].enabled = enabled;
        }


        private void Start()
        {
            GetSegments();
            loadCoroutine = StartCoroutine(LoadSegmentsRoutine());
        }

        private void OnDisable()
        {
            if (loadCoroutine != null)
            {
                StopCoroutine(loadCoroutine);
            }
        }

        /*private IEnumerator LoadSegmentsRoutine()
        {
            while (true)
            {
                int newX = Mathf.FloorToInt(playerTransform.position.x / chunksize);
                int newY = Mathf.FloorToInt(playerTransform.position.z / chunksize);

                if (x == newX && y == newY)
                {
                    yield return null;
                }

                x = newX;
                y = newY;

                // Load segments around the player
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        var key = (x + dx, y + dy);
                        if (loadedSegments.TryGetValue(key, out var loadedSegment))
                        {
                            foreach (var segment in loadedSegment)
                            {
                                segment.enabled = true;
                            }
                        }

                        if (loadedSegmentColliders.TryGetValue(key, out var loadedColliderList))
                        {
                            foreach (var collider in loadedColliderList)
                            {
                                collider.enabled = true;
                            }
                        }
                    }
                }

                // Unload segments far from the player
                foreach (Renderer segment in loadedSegments.Keys
                             .Where(key => Mathf.Abs(key.Item1 - x) > 1 || Mathf.Abs(key.Item2 - y) > 1)
                             .SelectMany(key => loadedSegments[key]))
                {
                    segment.enabled = false;
                }

                foreach (Collider collider in loadedSegmentColliders.Keys
                             .Where(key => Mathf.Abs(key.Item1 - x) > 1 || Mathf.Abs(key.Item2 - y) > 1)
                             .SelectMany(key => loadedSegmentColliders[key]))
                {
                    collider.enabled = false;
                }


                yield return new WaitForSeconds(1f); // adjust the interval as needed
            }
        }
        */

        private void GetSegments()
        {
            List<Renderer> allSegments = SegmentsParent.GetComponentsInChildren<Renderer>().ToList();

            foreach (Renderer segment in allSegments)
            {
                //get real segment position from mesh positions 
                Vector3 segmentPosition = segment.GetComponent<MeshFilter>().sharedMesh.bounds.center;

                int segmentX = Mathf.FloorToInt(segmentPosition.x / chunksize);
                int segmentY = Mathf.FloorToInt(segmentPosition.z / chunksize);

                var key = (segmentX, segmentY);
                if (!loadedSegments.ContainsKey(key))
                {
                    // Initialize the array for this key
                    loadedSegments[key] = new[] { segment };
                }

                loadedSegments[key] = loadedSegments[key].Append(segment).ToArray();

                Collider segmentCollider = segment.GetComponent<Collider>();

                if (segmentCollider)
                {
                    if (!loadedSegmentColliders.ContainsKey(key))
                    {
                        loadedSegmentColliders[key] = new[] { segmentCollider };
                    }

                    loadedSegmentColliders[key] = loadedSegmentColliders[key].Append(segmentCollider).ToArray();
                }
            }
            
            foreach (var segmentList in loadedSegments.Values)
            {
                foreach (var segment in segmentList)
                {
                    segment.enabled = false;
                }
            }

            foreach (var colliderList in loadedSegmentColliders.Values)
            {
                foreach (var collider in colliderList)
                {
                    collider.enabled = false;
                }
            }
            
            

            Debug.Log("Loaded " + loadedSegments.Count + " segments.");
        }
    }
}