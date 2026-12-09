using System.Collections;
using DefaultNamespace;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR.Features.Extensions.PerformanceSettings;

[RequireComponent(typeof(XROverWrittenSettings))]
public class VRModeSwitcher : GlobalAccessible<VRModeSwitcher>
{
    [SerializeField] private Button enableVRButton;
    [SerializeField] private Button disableVRButton;
    private Coroutine checkingRoutine;
    public bool vrRunning;
    XROverWrittenSettings xrOverWrittenSettings;

    [SerializeField] private Transform reerMirror;

    private Vector3 mirrorRotationVR = new(-17.93f, 5.728f, -0.96f);
    private Vector3 mirrorRotationNonVR = new(-12.55f, 1.9f, 0f);

    protected override void Awake()
    {
        base.Awake();
        xrOverWrittenSettings = GetComponent<XROverWrittenSettings>();
        xrOverWrittenSettings.DeInitXRSDK();
        if (checkingRoutine != null)
        {
            StopCoroutine(checkingRoutine);
        }


        checkingRoutine = StartCoroutine(CheckVRStatus());

        XrPerformanceSettingsFeature.SetPerformanceLevelHint(
            PerformanceDomain.Cpu,
            PerformanceLevelHint.Boost);
        XrPerformanceSettingsFeature.SetPerformanceLevelHint(
            PerformanceDomain.Gpu,
            PerformanceLevelHint.Boost);
    }

    private IEnumerator CheckVRStatus()
    {
        while (true)
        {
            vrRunning = XRGeneralSettings.Instance.Manager.isInitializationComplete;
            enableVRButton.gameObject.SetActive(!vrRunning);
            disableVRButton.gameObject.SetActive(vrRunning);
            yield return new WaitForSeconds(1f);
        }
    }

    private void OnEnable()
    {
        enableVRButton.onClick.AddListener(EnableVRMode);
        disableVRButton.onClick.AddListener(DisableVRMode);
    }

    private void Start()
    {
        reerMirror.localEulerAngles = mirrorRotationNonVR;
        RCC_InputManager.OnSwitchToVR += ToggleVRMode;
    }

    private void OnDestroy()
    {
        RCC_InputManager.OnSwitchToVR -= ToggleVRMode;
    }

    private void OnDisable()
    {
        enableVRButton.onClick.RemoveListener(EnableVRMode);
        disableVRButton.onClick.RemoveListener(DisableVRMode);
    }

    public void ToggleVRMode()
    {
        if (vrRunning)
        {
            DisableVRMode();
            Debug.Log("VR mode disabled");
        }
        else
        {
            EnableVRMode();
            Debug.Log("VR mode enabled");
        }
    }


    private void OnApplicationQuit()
    {
        DisableVRMode();
    }

    public void EnableVRMode()
    {
        reerMirror.localEulerAngles = mirrorRotationVR;
        xrOverWrittenSettings.RestartXRSDK();
    }

    public void DisableVRMode()
    {
        reerMirror.localEulerAngles = mirrorRotationNonVR;
        xrOverWrittenSettings.StopXRSDK();
        xrOverWrittenSettings.DeInitXRSDK();
    }
}