using UnityEngine;
using UnityEngine.XR.Management;

public class XROverWrittenSettings : MonoBehaviour
{
    public void RestartXRSDK()
    {
        StopXRSDK();
        TryInitXRSDK();
        StartXRSDK();
    }


    private void TryInitXRSDK()
    {
        if (XRGeneralSettings.Instance == null || XRGeneralSettings.Instance.AssignedSettings == null)
            return;


        if (XRGeneralSettings.Instance.AssignedSettings == null)
        {
            Debug.LogError(
                "Assigned GameObject for XR Management loading is invalid. No XR Providers will be automatically loaded.");
            return;
        }

        XRGeneralSettings.Instance.AssignedSettings.automaticLoading = false;
        XRGeneralSettings.Instance.AssignedSettings.automaticRunning = false;
        XRGeneralSettings.Instance.AssignedSettings.InitializeLoaderSync();
    }


    private void StartXRSDK()
    {
        if (XRGeneralSettings.Instance.AssignedSettings != null &&
            XRGeneralSettings.Instance.AssignedSettings.activeLoader != null)
        {
            XRGeneralSettings.Instance.AssignedSettings.StartSubsystems();
        }
    }

    public void StopXRSDK()
    {
        if (XRGeneralSettings.Instance.AssignedSettings != null &&
            XRGeneralSettings.Instance.AssignedSettings.activeLoader != null)
        {
            XRGeneralSettings.Instance.AssignedSettings.StopSubsystems();
        }
    }

    public void DeInitXRSDK()
    {
        if (XRGeneralSettings.Instance.AssignedSettings != null &&
            XRGeneralSettings.Instance.AssignedSettings.activeLoader != null)
        {
            XRGeneralSettings.Instance.AssignedSettings.DeinitializeLoader();
            //XRGeneralSettings.Instance.AssignedSettings = null;
        }
    }
}