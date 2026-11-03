using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;

public class LightFlasher : MonoBehaviour
{
    GameObject yellowLight;

    private void Start()
    {
        if (this.gameObject.name == "YellowLight")
        {
            this.transform.parent.AddComponent<LightFlasher>();
            Destroy(this.transform.GetComponent<LightFlasher>());
            return;
        }
        if (this.transform.Find("YellowLight") == null)
        {
            return;
        }
        yellowLight = this.transform.Find("YellowLight").gameObject;
        StartCoroutine(LightFlasherCR());
    }

    private IEnumerator LightFlasherCR()
    {
        while (true)
        {
            yellowLight.SetActive(true);
            yield return new WaitForSecondsRealtime(1.0f);
            yellowLight.SetActive(false);
            yield return new WaitForSecondsRealtime(1.0f);
        }
    }
}
