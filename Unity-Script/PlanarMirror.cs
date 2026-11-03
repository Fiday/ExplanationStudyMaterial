using System;
using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(Renderer))]
public class PlanarMirror : MonoBehaviour
{
    [Header("Reflection Texture")] public int textureSize = 4096;
    public int antiAliasing = 1;
    public LayerMask reflectionMask = ~0; // What the reflection camera can see
    public float clipPlaneOffset = 0.07f; // Push the clip plane a bit to avoid artifacts

    [Header("Performance")] public bool renderInSceneView = true;
    public bool disablePixelLights = true;

    static readonly int _ReflectionTex = Shader.PropertyToID("_ReflectionTex");
    static readonly int _ReflectionVP = Shader.PropertyToID("_ReflectionVP");
    private static readonly int BaseMap = Shader.PropertyToID("_BaseMap");

    [SerializeField] public Camera _reflectionCam;
    [SerializeField] RenderTexture _rt;
    Renderer _renderer;
    [SerializeField] private Material MirrorMaterialTemplate;
    [SerializeField] private Material _mirrorMaterialInstance;
    [SerializeField] private Camera mainCam;

    void OnEnable()
    {
        mainCam = Camera.main;

        _renderer = GetComponent<Renderer>();
        EnsureRT();
        EnsureCam();
        RenderPipelineManager.beginCameraRendering += OnBeginCameraRendering;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= OnBeginCameraRendering;
        Cleanup();
    }


    void EnsureRT()
    {
        if (_rt != null && (_rt.width != textureSize || _rt.height != textureSize ||
                            _rt.antiAliasing != Mathf.Max(1, antiAliasing)))
        {
            Debug.Log("PlanarReflection: Recreating RT");
            _rt.Release();
            DestroyImmediate(_rt);
            _rt = null;
        }

        if (_rt == null)
        {
            _rt = new RenderTexture(textureSize, textureSize, 16,
                UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_UNorm)
            {
                name = "PlanarReflectionRT_" + transform.parent.name,
                dimension = TextureDimension.Tex2D,
                antiAliasing = Mathf.Max(1, antiAliasing),
                depthStencilFormat = UnityEngine.Experimental.Rendering.GraphicsFormat.D32_SFloat_S8_UInt,
                useMipMap = false,
                autoGenerateMips = false,
                useDynamicScale = false,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };

            if (MirrorMaterialTemplate != null && _mirrorMaterialInstance == null)
            {
                _mirrorMaterialInstance = new Material(MirrorMaterialTemplate);
                _renderer.material = _mirrorMaterialInstance;
                // Set basemap of material to current texture of the material template
                _mirrorMaterialInstance.SetTexture(BaseMap, _rt);
            }
            else if (MirrorMaterialTemplate == null)
            {
                Debug.LogError("PlanarReflection: MirrorMaterialTemplate is not assigned.");
            }

            _rt.Create();
        }
    }

    void EnsureCam()
    {
        if (_reflectionCam == null)
        {
            var go = new GameObject("PlanarReflectionCamera_" + transform.parent.name, typeof(Camera));
            //go.hideFlags = HideFlags.HideAndDontSave;
            _reflectionCam = go.GetComponent<Camera>();
            _reflectionCam.cameraType = CameraType.Reflection;

            //_reflectionCam.stereoTargetEye = StereoTargetEyeMask.Both;
            _reflectionCam.enabled = false;
            _reflectionCam.transform.position = transform.position;
            _reflectionCam.transform.rotation = transform.rotation;
            _reflectionCam.targetTexture = _rt;
        }
    }

    void Cleanup()
    {
        if (_reflectionCam) DestroyImmediate(_reflectionCam.gameObject);
        if (_rt)
        {
            _rt.Release();
            DestroyImmediate(_rt);
        }
    }

    static Matrix4x4 CalculateOblique(Matrix4x4 proj, Vector4 clipPlaneCamera)
    {
        // Based on Unity oblique near-plane documentation
        Vector4 q;
        q.x = (Mathf.Sign(clipPlaneCamera.x) + proj.m02) / proj.m00;
        q.y = (Mathf.Sign(clipPlaneCamera.y) + proj.m12) / proj.m11;
        q.z = -1.0f;
        q.w = (1.0f + proj.m22) / proj.m23;

        Vector4 c = clipPlaneCamera * (2.0f / Vector4.Dot(clipPlaneCamera, q));

        proj.m20 = c.x;
        proj.m21 = c.y;
        proj.m22 = c.z + 1.0f;
        proj.m23 = c.w;
        return proj;
    }

    void OnBeginCameraRendering(ScriptableRenderContext ctx, Camera cam)
    {
        if (!enabled || !_renderer || !_renderer.sharedMaterial) return;
        if (cam != mainCam) return; // only render for main camera (not reflection cam, scene view, etc)
        if (cam.cameraType == CameraType.Reflection) return; // avoid recursion


        EnsureRT();
        EnsureCam();

        // Mirror plane (world space)
        var plane = new Plane(transform.forward, transform.position);

        // Optional: skip when camera is behind the mirror
        if (plane.GetDistanceToPoint(cam.transform.position) < 0f) return;

        // Quality tweak
        int oldPixelLightCount = QualitySettings.pixelLightCount;
        if (disablePixelLights) QualitySettings.pixelLightCount = 0;

        // Build reflection matrix for the plane
        Vector3 n = plane.normal;
        float d = -Vector3.Dot(n, transform.position);
        Matrix4x4 reflectionMat = Matrix4x4.identity;

        reflectionMat.m00 = 1 - 2 * n.x * n.x;
        reflectionMat.m01 = -2 * n.x * n.y;
        reflectionMat.m02 = -2 * n.x * n.z;
        reflectionMat.m03 = -2 * d * n.x;

        reflectionMat.m10 = -2 * n.y * n.x;
        reflectionMat.m11 = 1 - 2 * n.y * n.y;
        reflectionMat.m12 = -2 * n.y * n.z;
        reflectionMat.m13 = -2 * d * n.y;

        reflectionMat.m20 = -2 * n.z * n.x;
        reflectionMat.m21 = -2 * n.z * n.y;
        reflectionMat.m22 = 1 - 2 * n.z * n.z;
        reflectionMat.m23 = -2 * d * n.z;

        // ========== RENDER ONCE INTO THE RT (same as your original, mono path) ==========
        // We render the texture from the *main camera's* mono matrices (good enough).
        {
            Vector3 camPos = cam.transform.position;
            Vector3 newPos = reflectionMat.MultiplyPoint(camPos);

            _reflectionCam.worldToCameraMatrix = cam.worldToCameraMatrix * reflectionMat;

            Vector4 clipPlaneWorld = new Vector4(plane.normal.x, plane.normal.y, plane.normal.z,
                -Vector3.Dot(plane.normal, transform.position) - clipPlaneOffset);

            // Use camera-space plane relative to the reflectionCam view
            /*Vector4 clipPlaneCamera = CameraSpacePlane(_reflectionCam, clipPlaneWorld);
            _reflectionCam.projectionMatrix = cam.CalculateObliqueMatrix(clipPlaneCamera);*/
            _reflectionCam.projectionMatrix = cam.projectionMatrix;


            _reflectionCam.transform.position = newPos;
            _reflectionCam.transform.rotation = Quaternion.LookRotation(
                reflectionMat.MultiplyVector(cam.transform.forward),
                reflectionMat.MultiplyVector(cam.transform.up)
            );
            _reflectionCam.targetTexture = _rt;
            _reflectionCam.cullingMask = reflectionMask;


            WithInvertedCulling(() => _reflectionCam.Render());
        }

        // Feed texture
        var mat = _renderer.sharedMaterial;
        mat.SetTexture(_ReflectionTex, _rt);

        // ========== FEED PER-EYE VP MATRICES ==========
        // We compute VP for Left/Right using the *eye-specific* view/proj from the main cam,
        // reflected by the plane, and with per-eye oblique clip.
        Matrix4x4[] vps = new Matrix4x4[2];

        // If XR disabled, just fill both with the same vp
        if (!cam.stereoEnabled)
        {
            var viewReflected = cam.worldToCameraMatrix * reflectionMat;
            // Build oblique with that view:
            Vector4 clipPlaneCam = CameraSpacePlane(viewReflected, plane.normal,
                transform.position - plane.normal * clipPlaneOffset);
            Matrix4x4 proj = cam.projectionMatrix;
            proj = CalculateOblique(proj, clipPlaneCam);
            vps[0] = proj * viewReflected;
            vps[1] = vps[0];
        }
        else
        {
            // Left
            {
                var eye = Camera.StereoscopicEye.Left;
                Matrix4x4 viewEye = cam.GetStereoViewMatrix(eye);
                Matrix4x4 projEye = cam.GetStereoProjectionMatrix(eye);
                Matrix4x4 viewEyeReflected = viewEye * reflectionMat;

                Vector4 clipPlaneCam = CameraSpacePlane(viewEyeReflected, plane.normal,
                    transform.position - plane.normal * clipPlaneOffset);
                Matrix4x4 projOblique = CalculateOblique(projEye, clipPlaneCam);

                vps[0] = projOblique * viewEyeReflected;
            }
            // Right
            {
                var eye = Camera.StereoscopicEye.Right;
                Matrix4x4 viewEye = cam.GetStereoViewMatrix(eye);
                Matrix4x4 projEye = cam.GetStereoProjectionMatrix(eye);
                Matrix4x4 viewEyeReflected = viewEye * reflectionMat;

                Vector4 clipPlaneCam = CameraSpacePlane(viewEyeReflected, plane.normal,
                    transform.position - plane.normal * clipPlaneOffset);
                Matrix4x4 projOblique = CalculateOblique(projEye, clipPlaneCam);

                vps[1] = projOblique * viewEyeReflected;
            }
        }

        // Send both eyes’ matrices to the shader (matches float4x4 _ReflectionVP[2])
        mat.SetMatrixArray(_ReflectionVP, vps);

        if (disablePixelLights) QualitySettings.pixelLightCount = oldPixelLightCount;
    }

    static void WithInvertedCulling(Action render)
    {
        bool prev = GL.invertCulling;
        GL.invertCulling = true; // force inverted for reflections
        try
        {
            render();
        }
        finally
        {
            GL.invertCulling = prev; // ALWAYS restore
        }
    }

// Overload that matches your original helper signature
    static Vector4 CameraSpacePlane(Camera cam, Vector4 planeWorld)
    {
        Matrix4x4 worldToCamera = cam.worldToCameraMatrix;
        Vector3 normal = new Vector3(planeWorld.x, planeWorld.y, planeWorld.z);
        Vector3 point = -planeWorld.w * normal; // any point on plane
        Vector3 cPoint = worldToCamera.MultiplyPoint(point);
        Vector3 cNormal = worldToCamera.MultiplyVector(normal).normalized;
        return new Vector4(cNormal.x, cNormal.y, cNormal.z, -Vector3.Dot(cPoint, cNormal));
    }


    static Vector4 CameraSpacePlane(Matrix4x4 viewMatrix, Vector3 planeNormalWS, Vector3 planePointWS)
    {
        // Transform plane into camera space
        Vector3 n = viewMatrix.MultiplyVector(planeNormalWS).normalized;
        Vector3 p = viewMatrix.MultiplyPoint(planePointWS);
        return new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n));
    }

    /*
    static Matrix4x4 CalculateOblique(Matrix4x4 proj, Vector4 clipPlaneCamera)
    {
        Vector4 q;
        q.x = (Mathf.Sign(clipPlaneCamera.x) + proj.m02) / proj.m00;
        q.y = (Mathf.Sign(clipPlaneCamera.y) + proj.m12) / proj.m11;
        q.z = -1.0f;
        q.w = (1.0f + proj.m22) / proj.m23;

        Vector4 c = clipPlaneCamera * (2.0f / Vector4.Dot(clipPlaneCamera, q));

        proj.m20 = c.x;
        proj.m21 = c.y;
        proj.m22 = c.z + 1.0f;
        proj.m23 = c.w;
        return proj;
    }

    static Vector4 CameraSpacePlane(Matrix4x4 viewMatrix, Vector3 planeNormalWS, Vector3 planePointWS)
    {
        Vector3 n = viewMatrix.MultiplyVector(planeNormalWS).normalized;
        Vector3 p = viewMatrix.MultiplyPoint(planePointWS);
        return new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n));
    }
    */


    /*static Vector4 CameraSpacePlane(Camera cam, Vector4 planeWorld)
    {
        Matrix4x4 worldToCamera = cam.worldToCameraMatrix;
        Vector3 normal = new Vector3(planeWorld.x, planeWorld.y, planeWorld.z);
        Vector3 point = -planeWorld.w * normal; // any point on plane
        Vector3 cPoint = worldToCamera.MultiplyPoint(point);
        Vector3 cNormal = worldToCamera.MultiplyVector(normal).normalized;
        return new Vector4(cNormal.x, cNormal.y, cNormal.z, -Vector3.Dot(cPoint, cNormal));
    }*/
}