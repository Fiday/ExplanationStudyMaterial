using System;
using System.Collections;
using CesiumForUnity;
using UnityEngine;

public class MirrorManager : MonoBehaviour
{
    [SerializeField] private GameObject leftMirror;
    [SerializeField] private GameObject rightMirror;
    [SerializeField] private Transform camTransform;
    [SerializeField] private float angleThresholdLower = 18f;
    [SerializeField] private GameObject rearViewMirror; // Rearview mirror GameObject
    [SerializeField] private CesiumCameraManager cesiumCameraManager;
    // Threshold to determine left or right look

    private void Start()
    {
        if (leftMirror == null || rightMirror == null)
        {
            Debug.LogError("Left or Right mirror GameObject is not assigned.");
        }
        
        // set game objects layer to layer 26 and children too

        gameObject.layer = 28;
        foreach (Transform child in transform)
        {
            child.gameObject.layer = 28;
            child.GetChild(0).gameObject.layer = 28;
        }

        rearViewMirror.layer = 28;
        rearViewMirror.transform.GetChild(0).gameObject.layer = 28;
        rearViewMirror.transform.GetChild(1).gameObject.layer = 28;
        foreach (Transform child in rearViewMirror.transform.GetChild(1))
        {
            child.gameObject.layer = 28;
        }
        

        StartCoroutine(CheckLookDirection());
    }

    private void OnEnable()
    {
        if (cesiumCameraManager == null)
        {
            cesiumCameraManager = FindAnyObjectByType<CesiumCameraManager>();
        }
        //StartCoroutine(AddCameraToCameraManager());
    }

    private IEnumerator AddCameraToCameraManager()
    {
        
        
        PlanarMirror rearMirrorComponent = rearViewMirror.GetComponentInChildren<PlanarMirror>();

        while (!cesiumCameraManager)
        {
            yield return new WaitForSeconds(0.1f);
        }
        
        if (cesiumCameraManager.additionalCameras.Count > 1)
        {
            yield break;
        }

        while (true)
        {
            if (rearMirrorComponent._reflectionCam)
            {
                cesiumCameraManager.additionalCameras.Add(rearMirrorComponent._reflectionCam);
                break;
            }
            
            yield return new WaitForSeconds(0.1f);
        }
    }

    public IEnumerator CheckLookDirection()
    {
        while (true)
        {
            Vector3 toLeftMirror = leftMirror.transform.position - camTransform.position;

            float angleToLeftMirror = Vector3.Angle(camTransform.forward, toLeftMirror);


            if (angleToLeftMirror < angleThresholdLower)
            {
                leftMirror.SetActive(true);
                rightMirror.SetActive(false);
            }
            else
            {
                leftMirror.SetActive(false);
                rightMirror.SetActive(true);
            }

            yield return new WaitForSeconds(0.05f);
        }
    }
}