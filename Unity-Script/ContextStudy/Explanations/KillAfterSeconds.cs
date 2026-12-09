using UnityEngine;

public class KillAfterSeconds : MonoBehaviour
{
    [SerializeField] private float secondsToLive = 5f;
    
    private void Start()
    {
        Destroy(gameObject, secondsToLive);
    }
}
