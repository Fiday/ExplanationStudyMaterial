using UnityEngine;
using UnityEngine.Rendering;

/*  
*/
[RequireComponent(typeof(Renderer))]
public class PlanarMirrorMulti : MonoBehaviour
{
    [Header("Quality")] [Tooltip("Max RT size when the mirror is large on screen.")]
    public int maxTextureSize = 4096; // try 2048 on desktop

    [Tooltip("Min RT size when the mirror is tiny on screen.")]
    public int minTextureSize = 4096;

    [Tooltip("MSAA for reflection RT (1,2,4,8).")]
    public int antiAliasing = 1;

    [Tooltip("Push the clip plane slightly to avoid acne at the seam.")]
    public float clipPlaneOffset = 0.07f;

    [Header("Culling & Perf")] public LayerMask reflectionMask = ~0;

    [Tooltip("Skip rendering if mirror covers less than this fraction of the screen.")] [Range(0f, 0.2f)]
    public float minScreenCoverage = 0.005f; // 0.5%

    [Tooltip("Render only every N frames (per mirror). 1 = every frame.")]
    public int updateEveryNFrames = 1;

    static readonly int _ReflectionTex = Shader.PropertyToID("_ReflectionTex");
    static readonly int _ReflectionVP = Shader.PropertyToID("_ReflectionVP");

    public Camera s_SharedReflCam;

    Renderer _renderer;
    MaterialPropertyBlock _mpb;
    [SerializeField] private RenderTexture _rt;
    int _lastRenderedFrame = -999;

    void OnEnable()
    {
        _renderer = GetComponent<Renderer>();
        _mpb = new MaterialPropertyBlock();
        //EnsureSharedCamera();
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
    }

    void OnDisable()
    {
        //RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        //ReleaseRT();
    }

    void EnsureSharedCamera()
    {
        if (s_SharedReflCam == null)
        {
            var go = new GameObject("PlanarReflectionCamera (Shared)");
            //go.hideFlags = HideFlags.HideAndDontSave;
            s_SharedReflCam = go.AddComponent<Camera>();
        }

        s_SharedReflCam.enabled = false;
        s_SharedReflCam.cameraType = CameraType.Reflection;
        s_SharedReflCam.stereoTargetEye = StereoTargetEyeMask.Both;
        s_SharedReflCam.allowHDR = false;
    }

    void ReleaseRT()
    {
        if (_rt)
        {
            _rt.Release();
            DestroyImmediate(_rt);
            _rt = null;
        }
    }

    void EnsureRT(int size)
    {
        size = Mathf.Clamp(size, minTextureSize, maxTextureSize);
        if (_rt != null && (_rt.width != size || _rt.height != size || _rt.antiAliasing != Mathf.Max(1, antiAliasing)))
        {
            ReleaseRT();
        }

        if (_rt == null)
        {
            _rt = new RenderTexture(size, size, 16, RenderTextureFormat.ARGB32)
            {
                name = $"PlanarReflectionRT_{gameObject.name}",
                antiAliasing = Mathf.Max(1, antiAliasing),
                useMipMap = true,
                autoGenerateMips = true,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 0
            };
            _rt.Create();
        }
    }

    static bool AABBInFrustum(Camera cam, Bounds b)
    {
        var planes = GeometryUtility.CalculateFrustumPlanes(cam);
        return GeometryUtility.TestPlanesAABB(planes, b);
    }

    // Estimate how big this mirror appears on screen (0..1)
    float EstimateScreenCoverage(Camera cam)
    {
        var b = _renderer.bounds;
        Vector3[] corners = new Vector3[8];
        var c = b.center;
        var e = b.extents;
        int k = 0;
        for (int xi = -1; xi <= 1; xi += 2)
        for (int yi = -1; yi <= 1; yi += 2)
        for (int zi = -1; zi <= 1; zi += 2)
            corners[k++] = c + Vector3.Scale(e, new Vector3(xi, yi, zi));

        float minx = 1e9f, miny = 1e9f, maxx = -1e9f, maxy = -1e9f;
        int inFront = 0;
        for (int i = 0; i < 8; i++)
        {
            var v = cam.WorldToViewportPoint(corners[i]);
            if (v.z > 0) inFront++;
            minx = Mathf.Min(minx, v.x);
            maxx = Mathf.Max(maxx, v.x);
            miny = Mathf.Min(miny, v.y);
            maxy = Mathf.Max(maxy, v.y);
        }

        if (inFront == 0) return 0f;

        // Clamp to viewport
        minx = Mathf.Clamp01(minx);
        maxx = Mathf.Clamp01(maxx);
        miny = Mathf.Clamp01(miny);
        maxy = Mathf.Clamp01(maxy);
        float w = Mathf.Max(0, maxx - minx);
        float h = Mathf.Max(0, maxy - miny);
        return w * h; // fraction of screen area
    }


    void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
    {
        Debug.Log("PlanarMirrorMulti.OnBeginCameraRendering for " + cam.name);
        // Skip invalid cases and recursion
        if (!enabled || _renderer == null) return;
        if (cam.cameraType == CameraType.Reflection) return;
        if (!_renderer.isVisible) return;

        // Mirror plane (front is +transform.forward)
        var plane = new Plane(transform.forward, transform.position);

        // Skip if viewer is behind the mirror
        if (plane.GetDistanceToPoint(cam.transform.position) < 0f) return;

        // Frustum cull the mirror bounds
        if (!AABBInFrustum(cam, _renderer.bounds)) return;

        // Optional throttling
        if (updateEveryNFrames > 1 && (Time.frameCount - _lastRenderedFrame) < updateEveryNFrames) return;

        // Dynamic resolution based on screen coverage
        float coverage = EstimateScreenCoverage(cam);
        if (coverage < minScreenCoverage) return;

        int desired = minTextureSize;
        if (coverage > 0.15f) desired = maxTextureSize;
        else if (coverage > 0.04f) desired = Mathf.Max(minTextureSize, maxTextureSize / 2);
        else if (coverage > 0.01f) desired = Mathf.Max(minTextureSize, maxTextureSize / 4);
        //EnsureRT(desired);

        // Configure shared reflection camera (VR-safe: force mono)
        s_SharedReflCam.CopyFrom(cam);
        s_SharedReflCam.stereoTargetEye = StereoTargetEyeMask.None; // critical for XR
        s_SharedReflCam.useOcclusionCulling = false; // avoids jitter with flipped culling
        s_SharedReflCam.cullingMask = reflectionMask;
        s_SharedReflCam.targetTexture = _rt;
        s_SharedReflCam.cameraType = CameraType.Reflection;

        // Build reflection matrix
        Vector3 n = plane.normal.normalized;
        float d = -Vector3.Dot(n, transform.position);
        Matrix4x4 R = Matrix4x4.identity;
        R.m00 = 1 - 2 * n.x * n.x;
        R.m01 = -2 * n.x * n.y;
        R.m02 = -2 * n.x * n.z;
        R.m03 = -2 * d * n.x;
        R.m10 = -2 * n.y * n.x;
        R.m11 = 1 - 2 * n.y * n.y;
        R.m12 = -2 * n.y * n.z;
        R.m13 = -2 * d * n.y;
        R.m20 = -2 * n.z * n.x;
        R.m21 = -2 * n.z * n.y;
        R.m22 = 1 - 2 * n.z * n.z;
        R.m23 = -2 * d * n.z;
        R.m30 = 0;
        R.m31 = 0;
        R.m32 = 0;
        R.m33 = 1;

        // View transform
        Vector3 reflPos = R.MultiplyPoint(cam.transform.position);
        Quaternion reflRot =
            Quaternion.LookRotation(R.MultiplyVector(cam.transform.forward), R.MultiplyVector(cam.transform.up));
        s_SharedReflCam.worldToCameraMatrix = cam.worldToCameraMatrix * R;

        // Start from mono projection, then apply VR-safe oblique clip (Lengyel)
        s_SharedReflCam.projectionMatrix = cam.projectionMatrix; // center-eye-ish
        Vector4 clipPlaneWorld = new Vector4(n.x, n.y, n.z, -Vector3.Dot(n, transform.position) - clipPlaneOffset);
        Vector4 clipPlaneCamera = CameraSpacePlane(s_SharedReflCam, clipPlaneWorld);
        s_SharedReflCam.projectionMatrix = MakeOblique(s_SharedReflCam.projectionMatrix, clipPlaneCamera);

        // Render with inverted culling
        s_SharedReflCam.transform.SetPositionAndRotation(reflPos, reflRot);
        try
        {
            GL.invertCulling = true;
            s_SharedReflCam.Render();
        }
        finally
        {
            GL.invertCulling = false;
        }

        // Feed the per-renderer properties (works with shared materials)
        var vp = s_SharedReflCam.projectionMatrix * s_SharedReflCam.worldToCameraMatrix;
        _renderer.GetPropertyBlock(_mpb);
        _mpb.SetTexture(_ReflectionTex, _rt);
        _mpb.SetMatrix(_ReflectionVP, vp);
        _renderer.SetPropertyBlock(_mpb);

        _lastRenderedFrame = Time.frameCount;

        // Local helper: oblique near-plane projection (Eric Lengyel)
        Matrix4x4 MakeOblique(Matrix4x4 proj, Vector4 clip)
        {
            Vector4 q;
            q.x = (Mathf.Sign(clip.x) + proj.m02) / proj.m00;
            q.y = (Mathf.Sign(clip.y) + proj.m12) / proj.m11;
            q.z = -1f;
            q.w = (1f + proj.m22) / proj.m23;

            Vector4 c = clip * (2f / Vector4.Dot(clip, q));
            proj.m20 = c.x;
            proj.m21 = c.y;
            proj.m22 = c.z + 1f;
            proj.m23 = c.w;
            return proj;
        }
    }

    static Vector4 CameraSpacePlane(Camera cam, Vector4 planeWorld)
    {
        Matrix4x4 w2c = cam.worldToCameraMatrix;
        Vector3 n = new Vector3(planeWorld.x, planeWorld.y, planeWorld.z);
        Vector3 p = -planeWorld.w * n; // a point on plane
        Vector3 cP = w2c.MultiplyPoint(p);
        Vector3 cN = w2c.MultiplyVector(n).normalized;
        return new Vector4(cN.x, cN.y, cN.z, -Vector3.Dot(cP, cN));
    }
}