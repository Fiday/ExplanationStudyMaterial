using Logitech;
using System.Collections;
using UnityEngine;

public class SeatAdjuster : MonoBehaviour
{
    [SerializeField] private GameObject passThroughPlane;

    [SerializeField] private float allowedMovement = 0.25f;
    private Vector3 origPosition;

    private Transform trackingSpace;
    private Transform eyeAnchor;

    private Vector3 passThroughPlanePosOffset;
    private Quaternion passThroughPlaneRotOffset;

    void Start()
    {
        origPosition = transform.localPosition;
        trackingSpace = transform.GetChild(0);
        eyeAnchor = trackingSpace.Find("CenterEyeAnchor");

        GameObject newPassTroughPlane = Instantiate(passThroughPlane, this.transform.parent);
        newPassTroughPlane.transform.SetParent(this.transform);
        passThroughPlanePosOffset = newPassTroughPlane.transform.localPosition;
        passThroughPlaneRotOffset = newPassTroughPlane.transform.localRotation;
        DestroyImmediate(newPassTroughPlane);
    }

    void FixedUpdate()
    {
        bool hatDown = false;
        bool hatUp = false;
        bool hatLeft = false;
        bool hatRight = false;

        if (LogitechGSDK.LogiUpdate() && LogitechGSDK.LogiIsConnected(0))
        {
            var rec = LogitechGSDK.LogiGetStateUnity(0);
            switch (rec.rgdwPOV[0]) {
                case (0): hatUp = true; break;
                case (9000): hatRight = true; break;
                case (18000): hatDown = true; break;
                case (27000): hatLeft = true; break;
            }
        }

        if ((Input.GetKey(KeyCode.Q) || LogitechGSDK.LogiButtonTriggered(0, 24)) && transform.localPosition.y < origPosition.y + (allowedMovement / 2.0f))
        {
            transform.SetLocalPositionAndRotation(transform.localPosition + Vector3.up * 0.005f, transform.localRotation);
            passThroughPlanePosOffset -= Vector3.up * 0.001f;
        }
        if ((Input.GetKey(KeyCode.E) || LogitechGSDK.LogiButtonTriggered(0, 25)) && transform.localPosition.y > origPosition.y - (allowedMovement / 2.0f))
        {
            transform.SetLocalPositionAndRotation(transform.localPosition - Vector3.up * 0.005f, transform.localRotation);
            passThroughPlanePosOffset += Vector3.up * 0.001f;
        }
        if ((Input.GetKey(KeyCode.W) || hatUp) && transform.localPosition.z < origPosition.z + allowedMovement)         
        {
            transform.SetLocalPositionAndRotation(transform.localPosition + Vector3.forward * 0.001f, transform.localRotation);
            passThroughPlanePosOffset -= Vector3.forward * 0.001f;
        }
        if ((Input.GetKey(KeyCode.S) || hatDown) && transform.localPosition.z > origPosition.z - allowedMovement)
        {
            transform.SetLocalPositionAndRotation(transform.localPosition - Vector3.forward * 0.001f, transform.localRotation);
            passThroughPlanePosOffset += Vector3.forward * 0.001f;
        }
        if ((Input.GetKey(KeyCode.A) || hatLeft) && transform.localPosition.x > origPosition.x - allowedMovement)
        {
            transform.SetLocalPositionAndRotation(transform.localPosition + Vector3.left * 0.001f, transform.localRotation);
            passThroughPlanePosOffset -= Vector3.forward * 0.001f;
        }
        if ((Input.GetKey(KeyCode.D) || hatRight) && transform.localPosition.x < origPosition.x + allowedMovement)
        {
            transform.SetLocalPositionAndRotation(transform.localPosition - Vector3.left * 0.001f, transform.localRotation);
            passThroughPlanePosOffset += Vector3.left * 0.001f;
        }


        if (Input.GetKeyDown(KeyCode.LeftControl))
        {
            GameObject newPassTroughPlane = Instantiate(passThroughPlane, this.transform.parent);
            newPassTroughPlane.SetActive(true);
            newPassTroughPlane.transform.SetParent(eyeAnchor);
            newPassTroughPlane.transform.SetLocalPositionAndRotation(passThroughPlanePosOffset, passThroughPlaneRotOffset);
        }
        else if (Input.GetKey(KeyCode.LeftControl))
        {
            if (eyeAnchor.GetChild(0) != null)
            {
                eyeAnchor.GetChild(0).transform.SetLocalPositionAndRotation(passThroughPlanePosOffset, passThroughPlaneRotOffset);
            }
        }
        else if (Input.GetKeyUp(KeyCode.LeftControl))
        {
            StartCoroutine(DestroyEyeAnchorChildren());

            Quaternion trackingSpaceRot = Quaternion.Euler(0.0f, -eyeAnchor.localRotation.eulerAngles.y, 0.0f);
            trackingSpace.SetLocalPositionAndRotation(-eyeAnchor.localPosition, Quaternion.identity);
            this.transform.SetLocalPositionAndRotation(this.transform.localPosition, trackingSpaceRot);
        }
        else if (Input.GetKeyDown(KeyCode.V)) { 
            passThroughPlane.SetActive(!passThroughPlane.activeSelf);
        }
    }

    private IEnumerator DestroyEyeAnchorChildren()
    {
        while (eyeAnchor.childCount > 0)
        {
            Destroy(eyeAnchor.GetChild(0).gameObject);
            yield return new WaitForEndOfFrame();
        }
    }
}
