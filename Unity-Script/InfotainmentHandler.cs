using UnityEngine;
using UnityEngine.UI;

public class InfotainmentHandler : MonoBehaviour
{
    [SerializeField] private GameObject testButton;
    void Start()
    {
#if !UNITY_EDITOR
        if (Display.displays.Length > 1)
        {
            Display.displays[1].Activate(1920, 1080, 60);
        }
        else
        {
            Debug.LogError("Secondary Display not available! - Disabling Infotainment...");
            this.gameObject.SetActive(false);
        }
#endif
    }

    public void OnTestButtonClick()
    {
        testButton.GetComponent<Image>().color = new Color(Random.Range(0.0f, 1.0f), Random.Range(0.0f,1.0f), Random.Range(0.0f, 1.0f));
    }
}
