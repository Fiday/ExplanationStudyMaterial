using System;
using System.Collections;
using DefaultNamespace;
using UnityEngine;

public class ResetView : MonoBehaviour
{
    [SerializeField] private Transform headPosition;
    [SerializeField] private Transform VrTransform;
    [SerializeField] private Transform VrCamera;
    Coroutine resetRoutine;
    bool resetting = false;

    public void ResetVrView()
    {
        if (resetRoutine != null) StopCoroutine(resetRoutine);
        
        if (!GlobalAccessible<VRModeSwitcher>.Instance.vrRunning)
        {
            Reset();
        }
        else
        {
            if (!resetting)
            {
                resetting = true;
                resetRoutine = StartCoroutine(ResetViewRoutine());
                return;
            }
        }

        resetting = false;
    }

    private void Reset()
    {
        Vector3 headOffset = VrTransform.position - VrCamera.position;
        VrTransform.position = headPosition.position + headOffset;
        Vector3 headRotationOffset = VrTransform.eulerAngles - VrCamera.eulerAngles;

        Quaternion headRotation = Quaternion.Euler(0, headRotationOffset.y + headPosition.eulerAngles.y, 0);
        VrTransform.rotation = headRotation;
    }

    private IEnumerator ResetViewRoutine()
    {
        while (resetting)
        {
            yield return new WaitForEndOfFrame();
            Reset();
            yield return null;
        }
    }

    private void Start()
    {
        RCC_InputManager.OnResetView += ResetVrView;
    }

    private void OnDestroy()
    {
        RCC_InputManager.OnResetView -= ResetVrView;
    }
}