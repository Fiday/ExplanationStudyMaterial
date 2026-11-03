using System;
using UnityEngine;
#if ENABLE_VR || XR_MANAGEMENT || UNITY_XR
using UnityEngine.XR;
#endif

[ExecuteAlways]
public class PlanarMirrorVR : MonoBehaviour
{
    public Camera xrMainCamera; // Your XR rig’s main camera
    public Camera reflectionCam; // Offscreen reflection camera
    public RenderTexture reflectionRT; // Assigned in inspector (same size as eye tex, or smaller for perf)
    public Material mirrorMaterial; // Material using the shader above

    // Mirror plane (object’s up assumed as normal; tweak if needed)
    public Transform mirrorPlane; // Usually the mirror mesh transform

    private void Awake()
    {
        EnsureSharedCamera();
    }

    void EnsureSharedCamera()
    {
        if (reflectionCam == null)
        {
            var go = new GameObject("PlanarReflectionCamera (Shared)");
            //go.hideFlags = HideFlags.HideAndDontSave;
            reflectionCam = go.AddComponent<Camera>();
        }

        reflectionCam.enabled = false;
        reflectionCam.cameraType = CameraType.Reflection;
        reflectionCam.stereoTargetEye = StereoTargetEyeMask.Both;
        reflectionCam.allowHDR = false;
    }

    void LateUpdate()
    {
        if (!xrMainCamera || !reflectionCam || !reflectionRT || !mirrorMaterial || !mirrorPlane) return;

        // --- 1) Build center-eye pose ---
        Vector3 centerPos = xrMainCamera.transform.position;
        Quaternion centerRot = xrMainCamera.transform.rotation;

#if ENABLE_VR || XR_MANAGEMENT || UNITY_XR
        if (XRSettings.isDeviceActive)
        {
            var leftPos = xrMainCamera.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse.GetColumn(3);
            var rightPos = xrMainCamera.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse.GetColumn(3);
            // average positions
            centerPos = 0.5f * (new Vector3(leftPos.x, leftPos.y, leftPos.z) +
                                new Vector3(rightPos.x, rightPos.y, rightPos.z));

            // average rotations (approx): slerp 0.5 between per-eye rotations
            var leftRot = Quaternion.LookRotation(
                (xrMainCamera.GetStereoViewMatrix(Camera.StereoscopicEye.Left).inverse.GetColumn(2) * -1f).xyz(),
                xrMainCamera.transform.up);
            var rightRot = Quaternion.LookRotation(
                (xrMainCamera.GetStereoViewMatrix(Camera.StereoscopicEye.Right).inverse.GetColumn(2) * -1f).xyz(),
                xrMainCamera.transform.up);
            centerRot = Quaternion.Slerp(leftRot, rightRot, 0.5f);
        }
#endif

        // --- 2) Position the reflection camera using the center-eye pose, mirrored across the plane ---
        var planePos = mirrorPlane.position;
        var planeNrm = mirrorPlane.up; // change if your mirror normal is different

        // Reflect a point across a plane
        Vector3 ReflectPoint(Vector3 p)
        {
            float d = Vector3.Dot(p - planePos, planeNrm);
            return p - 2f * d * planeNrm;
        }

        // Reflect a rotation across a plane (flip forward vector)
        Quaternion ReflectRotation(Quaternion q)
        {
            var fwd = q * Vector3.forward;
            var up = q * Vector3.up;
            fwd = Vector3.Reflect(fwd, planeNrm);
            up = Vector3.Reflect(up, planeNrm);
            return Quaternion.LookRotation(fwd, up);
        }

        reflectionCam.transform.position = ReflectPoint(centerPos);
        reflectionCam.transform.rotation = ReflectRotation(centerRot);

        // Oblique clip plane so we only render the reflected side
        var camSpacePlane = CameraSpacePlane(reflectionCam, planePos, planeNrm, 1.0f);
        var proj = xrMainCamera.projectionMatrix;
        var oblique = proj;
        CalculateObliqueMatrix(ref oblique, camSpacePlane);
        reflectionCam.projectionMatrix = oblique;

        // Render
        reflectionCam.targetTexture = reflectionRT;
        reflectionCam.Render();

        // --- 3) Set shader uniforms (center-eye) ---
        var vp = reflectionCam.projectionMatrix * reflectionCam.worldToCameraMatrix;
        mirrorMaterial.SetMatrix("_ReflectionVP", vp);
        mirrorMaterial.SetVector("_CenterEyePos", centerPos);
        mirrorMaterial.SetTexture("_ReflectionTex", reflectionRT);
    }

    // Helpers
    static Vector4 CameraSpacePlane(Camera cam, Vector3 pos, Vector3 normal, float sideSign)
    {
        Vector3 offsetPos = pos + normal * 0.01f; // bias
        Matrix4x4 m = cam.worldToCameraMatrix;
        Vector3 cPos = m.MultiplyPoint(offsetPos);
        Vector3 cNormal = m.MultiplyVector(normal).normalized * sideSign;
        return new Vector4(cNormal.x, cNormal.y, cNormal.z, -Vector3.Dot(cPos, cNormal));
    }

    static void CalculateObliqueMatrix(ref Matrix4x4 projection, Vector4 clipPlane)
    {
        // From Unity’s mirror sample
        Vector4 q = projection.inverse * new Vector4(
            Mathf.Sign(clipPlane.x), Mathf.Sign(clipPlane.y), 1.0f, 1.0f
        );
        Vector4 c = clipPlane * (2.0f / Vector4.Dot(clipPlane, q));
        projection[2] = c.x - projection[3];
        projection[6] = c.y - projection[7];
        projection[10] = c.z - projection[11];
        projection[14] = c.w - projection[15];
    }
}

static class VecExt
{
    public static Vector3 xyz(this Vector4 v) => new Vector3(v.x, v.y, v.z);
}