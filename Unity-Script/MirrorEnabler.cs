using UnityEngine;

public class MirrorEnabler : MonoBehaviour
{
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.M))
        {
            for (int child = 0; child < transform.childCount; child++)
            {
                transform.GetChild(child).gameObject.SetActive(!transform.GetChild(child).gameObject.activeSelf);
            }
        }
    }
}
