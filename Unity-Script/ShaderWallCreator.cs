using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using DefaultNamespace;
using NUnit.Framework;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

public class ShaderWallCreator : MonoBehaviour
{
    [SerializeField] private bool createBinary = false;

    [SerializeField] private LayerMask wallLayer;
    [SerializeField] private GameObject envParent;
    [SerializeField] private GameObject newWallsParent;
    [SerializeField] private Material wallMaterial;
    [SerializeField] private Material debugMaterial;
    [SerializeField] private Material debugMaterial1;
    [SerializeField] private Material debugMaterial2;
    [SerializeField] private Material debugMaterial3;
    [SerializeField] private Material debugMaterial4;
    [SerializeField] private Material debugMaterial5;
    [SerializeField] private Material debugMaterial6;

    [SerializeField] private List<Material> streetMaterial;
    [SerializeField] private GameObject duplicateParent;

    private Dictionary<Guid, List<Vector3>> wallData = new();

    private Dictionary<Guid, List<(Guid wallId, int cornerIndex)>> CeilingCorners = new();


    private Dictionary<Guid, (GameObject child, bool exclude, bool consideredWall)> wallObjects = new();
    private Dictionary<Guid, (GameObject wall, List<Vector3> corners)> wallWithCorners = new();
    private Dictionary<GameObject, Guid> AllCorners = new();

    [SerializeField] private List<GameObject> SelectedWallsToDelete = new();

    [SerializeField] private List<Image> cornersReadyToCreate = new();

    [SerializeField] private Button LoadFileButton;
    [SerializeField] private Button SaveFileButton;
    [SerializeField] private Button CreateWallButton;
    [SerializeField] private Button UpdateWallButton;
    [SerializeField] private Button ShowPotentialRemoveWallsButton;

    [SerializeField] private bool DebugMode = true;

    [SerializeField] private Guid selectedWallId;


    private void Start()
    {
        //CreateWallBinary();
        //LoadWallBinaryFile();
        //CreateStreetDuplicate();
        //CreateWallBinary();
        //RemoveOppositeWalls();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Delete))
        {
            ExcludeWall();
        }
    }


    private void OnEnable()
    {
        FreeFlyCamera.Instance.OnClick += ToggleWallInclusion;
        FreeFlyCamera.Instance.OnMiddleClick += HideWall;
        LoadFileButton.onClick.AddListener(LoadWallBinaryFile);
        SaveFileButton.onClick.AddListener(CreateWallBinaryFile);
        ShowPotentialRemoveWallsButton.onClick.AddListener(RemoveOppositeWalls);
        CreateWallButton.onClick.AddListener(Createwall);
        UpdateWallButton.onClick.AddListener(UpdateWall);
    }

    private void UpdateWall()
    {
        //save all walls that are not excluded
        wallData.Clear();

        foreach (var kv in wallObjects.Where(kv => !kv.Value.exclude))
        {
            MeshFilter mf = kv.Value.child.GetComponent<MeshFilter>();
            List<Vector3> vertices = mf.sharedMesh.vertices.ToList();

            wallData.Add(kv.Key, vertices);
        }

        (int, string) result = DictionaryBinarySerializer.Save("wallBinary_" + DateTime.Now + ".dat", wallData);
        if (result.Item1 == 0)
        {
            InfoTextManager.Instance.DisplayInfoText("Failed to update Wall Binary File", 2);
            return;
        }
        else
        {
            InfoTextManager.Instance.DisplayInfoText("Wall Binary File Updated with " +
                                                                       wallData.Count + " walls. " + result.Item2);
        }
    }

    private void Createwall()
    {
    }


    private void HideWall(GameObject clickedobject)
    {
        Guid id = Guid.Parse(clickedobject.name);

        if (wallObjects.ContainsKey(id))
        {
            var entry = wallObjects[id];
            wallObjects[id] = (entry.child, true, entry.consideredWall);
        }

        clickedobject.SetActive(false);
    }

    private Vector3 GetAverageVertexPosition(Mesh mesh)
    {
        Vector3 averagePosition = mesh.vertices.Aggregate(Vector3.zero, (current, vertex) => current + vertex);

        averagePosition /= mesh.vertexCount;

        return averagePosition;
    }

    private void RemoveOppositeWalls()
    {
        for (int i = 0; i < wallObjects.Count; i++)
        {
            if (wallObjects.ElementAt(i).Value.exclude)
            {
                continue;
            }

            MeshFilter meshFilter = wallObjects.ElementAt(i).Value.child.GetComponent<MeshFilter>();
            Mesh mesh = meshFilter.sharedMesh;
            // create a Line that sticks out of the wall to determine which side is the front
            Vector3 normal = GetLocalPlaneNormal(mesh);

            Vector3 averagePosition = GetAverageVertexPosition(mesh);

            int layer = LayerMask.GetMask("Wall");

            Physics.Raycast(averagePosition + envParent.transform.position, normal,
                out RaycastHit hitInfo, 40f, layer);

            //Debug.DrawRay(averagePosition + envParent.transform.position, normal * 40f, Color.green, 1000f);


            if (hitInfo.collider != null)
            {
                MeshFilter meshFilter1 = hitInfo.collider.gameObject.GetComponent<MeshFilter>();
                Mesh mesh1 = meshFilter1.sharedMesh;
                // create a Line that sticks out of the wall to determine which side is the front
                Vector3 normal1 = GetLocalPlaneNormal(mesh1);

                Vector3 averagePosition1 = GetAverageVertexPosition(mesh1);

                Physics.Raycast(averagePosition1 + envParent.transform.position, normal1,
                    out RaycastHit hitInfo1, 40f, layer);

                //Debug.DrawRay(averagePosition1 + envParent.transform.position, normal1 * 20f, Color.red, 1000f);

                if (hitInfo1.collider != null)
                {
                    if (hitInfo1.collider.gameObject == wallObjects.ElementAt(i).Value.child)
                    {
                        wallObjects[wallObjects.ElementAt(i).Key] = (wallObjects.ElementAt(i).Value.child, false, true);
                        wallObjects[Guid.Parse(hitInfo.collider.gameObject.name)] =
                            (hitInfo.collider.gameObject, false, true);
                        UpdateColorOfWall(wallObjects.ElementAt(i).Key);
                        UpdateColorOfWall(Guid.Parse(hitInfo.collider.gameObject.name));
                    }
                }
            }
        }

        /*
        foreach (var go in wallObjects.Where(kv => kv.Value.exclude).Select(kvp => kvp.Value.child))
        {
            DestroyImmediate(go);

        }
        foreach (var go in wallObjects.Where(kv => kv.Value.exclude).Select(kvp => kvp.Value.child))
        {
            DestroyImmediate(go);

        }*/
    }

    public void ToggleWallInclusion(GameObject go)
    {
        Debug.Log("Clicked on " + go.name);

        try
        {
            Guid id = Guid.Parse(go.name);

        if (wallObjects.ContainsKey(id))
        {
            selectedWallId = id;
            //var entry = wallObjects[id];
            //wallObjects[id] = (entry.child, entry.exclude = !entry.exclude, entry.consideredWall);
        }

        }
        catch (Exception e)
        {
            Debug.LogWarning("Clicked object is not a wall: " + e.Message);
        }
        
     
    }

    public void ExcludeWall()
    {
        if (selectedWallId == Guid.Empty) return;

        var entry = wallObjects[selectedWallId];
        wallObjects[selectedWallId] = (entry.child, entry.exclude = !entry.exclude, entry.consideredWall);

        UpdateColorOfWall(selectedWallId);
    }


    public void UpdateColorOfWall(Guid id)
    {
        if (wallObjects.TryGetValue(id, out var entry))
        {
            if (DebugMode)
            {
                if (entry.exclude)
                {
                    entry.child.GetComponent<Renderer>().material = debugMaterial2;
                    return;
                }

                if (!entry.consideredWall)
                {
                    DestroyImmediate(entry.child);
                }

                //   entry.child.GetComponent<Renderer>().material = entry.consideredWall ? debugMaterial1 : debugMaterial6;
            }
            else
            {
                entry.child.GetComponent<Renderer>().material = null;
            }
        }
    }

    private void CreateWallBinaryFile()
    {
        InfoTextManager.Instance.DisplayInfoText("Creating Wall Binary File");

        wallData.Clear();
        // Get every Child 

        MeshRenderer[] meshRenderers = newWallsParent.GetComponentsInChildren<MeshRenderer>();

        foreach (MeshRenderer meshRenderer in meshRenderers)
        {
            MeshFilter mf = meshRenderer.GetComponent<MeshFilter>();
            List<Vector3> vertices = mf.sharedMesh.vertices.ToList();

            wallData.Add(Guid.NewGuid(), vertices);
        }

        /*var newWallObjects = new Dictionary<Guid, (List<Vector3> vertices)>();

        foreach (var kv in wallData)
        {
            newWallObjects.Add(kv.Key, (kv.Value, false, true));
        }*/

        (int, string) result = DictionaryBinarySerializer.Save("wallBinary.dat", wallData);

        if (result.Item1 == 1)
        {
            InfoTextManager.Instance.DisplayInfoText("Failed to create Wall Binary File", 2);
            return;
        }

        InfoTextManager.Instance.DisplayInfoText("Wall Binary File Created with " + wallData.Count +
                                                                   " walls. " + result.Item2);
    }

    private void LoadWallBinaryFile()
    {
        //Get most recent wallBinary.dat file in Application.dataPath
        InfoTextManager.Instance.DisplayInfoText("Loading Wall Binary File");

        List<string> files = Directory
            .GetFiles(Path.Combine(Path.Combine(Application.streamingAssetsPath, "wallfiles")), "wallBinary_*.dat")
            .ToList();
        if (files.Count == 0)
        {
            InfoTextManager.Instance.DisplayInfoText("No Wall Binary File found", 1);
            return;
        }


        files.Sort();
        string latestFile = files[^1];

        wallData = DictionaryBinarySerializer.Load(latestFile);

        if (wallData == null || wallData.Count == 0)
        {
            InfoTextManager.Instance.DisplayInfoText(
                "Failed to load Wall Binary File or file is empty", 2);
            return;
        }

        foreach (var kv in wallData)
        {
            CreateMeshFromVertices(kv.Value);
            if (DebugMode)
            {
                //CreateCornersFromVertices(kv.Value, kv.Key);
            }
        }

        InfoTextManager.Instance.DisplayInfoText("Loaded Wall Binary File with name " + latestFile +
                                                                   wallData.Count + " walls");
    }

    private void LoadCeilingBinaryFile()
    {
        CeilingCorners = DictionaryBinarySerializer.LoadCeiling("ceilingCorners.dat");
    }


    private GameObject CreateMeshFromVertices(List<Vector3> vertices)
    {
        Mesh mesh = new Mesh();

        vertices[1] += new Vector3(0f, 5f, 0f);
        vertices[2] += new Vector3(0f, 5f, 0f);

        //vertices = vertices.Select(v => sortedVertices.Contains(v) ? new Vector3(v.x, v.y + 10f, v.z) : v).ToList();

        mesh.SetVertices(vertices);
        int[] triangles = new int[(vertices.Count - 2) * 3];
        for (int i = 0; i < vertices.Count - 2; i++)
        {
            triangles[i * 3] = 0;
            triangles[i * 3 + 1] = i + 1;
            triangles[i * 3 + 2] = i + 2;
        }


        mesh.triangles = triangles;

        // Recalculate normals and bounds
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();

        // Create GameObject to hold the mesh
        GameObject wallObject = new GameObject("WallMesh")
        {
            transform =
            {
                parent = transform
            }
        };

        wallObject.transform.position += envParent.transform.position;
        MeshFilter mf = wallObject.AddComponent<MeshFilter>();
        mf.mesh = mesh;
        MeshRenderer mr = wallObject.AddComponent<MeshRenderer>();

        if (DebugMode)
        {
            mr.material = debugMaterial1;
        }
        else
        {
            mr.material = wallMaterial;
        }

        return wallObject;
    }


    private List<GameObject> CreateCornersFromVertices(List<Vector3> vertices, Guid wallId)
    {
        List<GameObject> cornerObjects = new List<GameObject>();

        int i = 0;
        foreach (var vertex in vertices)
        {
            GameObject corner = GameObject.CreatePrimitive(PrimitiveType.Cube);
            corner.transform.SetParent(wallObjects[wallId].child.transform);
            corner.transform.position = vertex + envParent.transform.position;

            switch (i)
            {
                case 0:
                    corner.transform.localScale = new Vector3(0.1f, 0.2f, 0.3f);
                    break;
                case 1:
                    corner.transform.localScale = new Vector3(0.2f, 0.3f, 0.1f);
                    break;
                case 2:
                    corner.transform.localScale = new Vector3(0.3f, 0.1f, 0.2f);
                    break;
                case 3:
                    corner.transform.localScale = new Vector3(0.2f, 0.2f, 0.2f);
                    break;
            }

            corner.name = wallId.ToString();

            corner.GetComponent<Renderer>().material = i++ switch
            {
                0 => debugMaterial3,
                1 => debugMaterial4,
                2 => debugMaterial5,
                3 => debugMaterial6,
                _ => corner.GetComponent<Renderer>().material
            };

            cornerObjects.Add(corner);
            AllCorners.Add(corner, wallId);
        }

        return cornerObjects;
    }

    private void CreateWallBinary()
    {
        MeshRenderer[] meshRenderers = envParent.GetComponentsInChildren<MeshRenderer>();

        List<MeshRenderer> meshRendererList = meshRenderers
            .Where(mr => mr != null && mr.sharedMaterial != null && mr && mr.sharedMaterial == wallMaterial).ToList();

        foreach (var meshRenderer in meshRendererList)
        {
            if (IsWall(meshRenderer.gameObject))
            {
                GameObject go = CreateMeshFromVertices(meshRenderer.gameObject.GetComponent<MeshFilter>().sharedMesh
                    .vertices.ToList());

                go.layer = 20;

                Mesh mesh = go.GetComponent<MeshFilter>().sharedMesh;
                MeshCollider mc = go.AddComponent<MeshCollider>();

                mc.sharedMesh = mesh;

                Guid id = Guid.NewGuid();

                go.name = id.ToString();


                /*Debug.Log(meshRenderer.gameObject.name);
                meshRenderer.gameObject.GetComponent<Renderer>().material =
                    isNextToRoad ? debugMaterial1 : debugMaterial2;*/

                wallObjects.Add(id, (go, false, true));
                //List<GameObject> corners = CreateCornersFromVertices(mesh.vertices.ToList(), Guid.Parse(go.name));
            }
        }

        float checkDistance = 6f;
        Physics.queriesHitBackfaces = true;

        // Create dublicate of Dictionary to not modify the original while iterating

        Dictionary<Guid, (GameObject child, bool exclude, bool consideredWall)> wallObjectsCopy =
            new Dictionary<Guid, (GameObject child, bool exclude, bool consideredWall)>(wallObjects);


        foreach (var kvp in wallObjects)
        {
            GameObject go = kvp.Value.child;

            bool isNextToRoad = IsNextToRoad(go, checkDistance);

            wallObjectsCopy[kvp.Key] = (go, kvp.Value.exclude, isNextToRoad);
        }

        wallObjects = wallObjectsCopy;

        Physics.queriesHitBackfaces = false;

        foreach (var tuple in wallObjects)
        {
            UpdateColorOfWall(tuple.Key);
        }

        InfoTextManager.Instance.DisplayInfoText("Wall Binary Created with " + wallObjects.Count +
                                                                   " walls.");
    }

    private void CreateStreetDuplicate()
    {
        MeshRenderer[] meshRenderers = envParent.GetComponentsInChildren<MeshRenderer>();
        foreach (MeshRenderer meshRenderer in meshRenderers)
        {
            if (streetMaterial.Contains(meshRenderer.sharedMaterial))
            {
                GameObject go = Instantiate(meshRenderer.gameObject, meshRenderer.transform.position,
                    meshRenderer.transform.rotation,
                    duplicateParent.transform);

                go.transform.position += new Vector3(0f, 5f, 0f);

                MeshRenderer mr = go.GetComponent<MeshRenderer>();
                mr.material = debugMaterial;
            }
        }

        Debug.Log("Wall Binary Created");
    }

    Vector3 GetLocalPlaneNormal(Mesh mesh)
    {
        Vector3[] v = mesh.vertices;

        // Use first triangle (0,1,2)
        Vector3 edge1 = v[1] - v[0];
        Vector3 edge2 = v[2] - v[0];

        return Vector3.Cross(edge1, edge2).normalized;
    }

    Vector3 GetWorldPlaneNormal(GameObject go)
    {
        var mf = go.GetComponent<MeshFilter>();
        if (!mf) return Vector3.zero;

        Vector3 localNormal = GetLocalPlaneNormal(mf.sharedMesh);
        return go.transform.TransformDirection(localNormal).normalized;
    }

    float AngleToUp(Vector3 normal)
    {
        return Vector3.Angle(normal, Vector3.up);
    }

    bool IsWall(GameObject go, float tolerance = 10f)
    {
        Vector3 normal = GetWorldPlaneNormal(go);
        float angle = Vector3.Angle(normal, Vector3.up);

        bool correctOrientation = Mathf.Abs(angle - 90f) <= tolerance;

        return correctOrientation;
    }

    bool IsNextToRoad(GameObject go, float checkDistance = 5f)
    {
        // check behind the wall at a 45 degree angle down if there is an object with street material within checkDistance
        MeshFilter meshFilter = go.GetComponent<MeshFilter>();
        Mesh mesh = meshFilter.sharedMesh;
        // create a Line that sticks out of the wall to determine which side is the front
        Vector3 normal = GetLocalPlaneNormal(mesh);

        Vector3 averagePosition = GetAverageVertexPosition(mesh) + new Vector3(0f, 1f, 0f);

        int layer = LayerMask.GetMask("Default");

        Vector3 checkDirection = (-normal + Vector3.down).normalized; // 45 degree angle down

        Physics.Raycast(averagePosition + envParent.transform.position, checkDirection,
            out RaycastHit hitInfo, checkDistance, layer);

        /*GameObject startPoint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        startPoint.transform.position = averagePosition + envParent.transform.position;
        startPoint.transform.localScale = Vector3.one * 0.2f;
        startPoint.GetComponent<Renderer>().material = debugMaterial4;
        startPoint.name = "StartPoint";*/

        //draw the ray red if no hits, green if hits
        if (hitInfo.collider != null)
        {
            // Create primitive sphere at hit point and startPosition for debugging

            /*GameObject sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.transform.position = hitInfo.point;
            sphere.transform.localScale = Vector3.one * 0.2f;
            sphere.GetComponent<Renderer>().material = debugMaterial3;
            sphere.name = "HitPoint";*/

            MeshRenderer mr = go.GetComponent<MeshRenderer>();

            int i = CheckNumberOfWalls(mr, averagePosition + envParent.transform.position, checkDirection,
                checkDistance, wallLayer);

            if (i is 1 or 0)
            {
                /*Debug.DrawRay(averagePosition + envParent.transform.position, checkDirection * checkDistance,
                    Color.black, 1000f);*/
                return true;
            }
        }

        //Debug.DrawRay(averagePosition + envParent.transform.position, checkDirection * checkDistance, Color.red, 1000f);

        /*
        foreach (var hit in hits)
        {
            MeshRenderer mr = hit.collider.gameObject.GetComponent<MeshRenderer>();
            if (mr != null && streetMaterial.Contains(mr.sharedMaterial))
            {
                return true;
            }
        }*/

        return false;
    }

    private int CheckNumberOfWalls(MeshRenderer original, Vector3 origin, Vector3 dir,
        float distance, LayerMask wallMask)
    {
        LayerMask allLayers = ~0; // All layers

        dir.Normalize();
        var hits = Physics.RaycastAll(origin, dir, distance, allLayers);
        //Debug.DrawRay(origin, dir * distance, Color.magenta, 2f);

        int wallCount = 0;

        foreach (var hit in hits)
        {
            // collider may be on a child, renderer on parent
            var mr = hit.collider.GetComponentInParent<MeshRenderer>();

            // debug point

            if (mr != null && mr != original && mr.sharedMaterial == debugMaterial1)
            {
                /*var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                sphere.transform.position = hit.point;
                sphere.transform.localScale = Vector3.one * 0.1f;
                sphere.GetComponent<Renderer>().material = debugMaterial5;
                sphere.name = "WallCheckHitPoint";*/

                wallCount++;
            }
        }

        return wallCount;
    }
}