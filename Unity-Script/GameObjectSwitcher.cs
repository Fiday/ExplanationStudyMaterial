using System.Collections;
using UnityEngine;

public class GameObjectSwitcher : MonoBehaviour
{
    [SerializeField] private GameObject gameObject1;
    [SerializeField] private GameObject gameObject2;
    [SerializeField, Min(0.05f)] private float switchTimer = 1.0f;
    [SerializeField, Min(0.05f)] private float variance = 0.01f;
    
    private void Start()
    {
        StartCoroutine(GameObjectSwitcherCR());
        gameObject1.SetActive(true);
        gameObject2.SetActive(false);
    }

    private IEnumerator GameObjectSwitcherCR()
    {
        while (true)
        {
            gameObject1.SetActive(!gameObject1.activeSelf);
            gameObject2.SetActive(!gameObject2.activeSelf);
            yield return new WaitForSeconds(switchTimer + Random.Range(-variance, variance));
        }
    }
}
