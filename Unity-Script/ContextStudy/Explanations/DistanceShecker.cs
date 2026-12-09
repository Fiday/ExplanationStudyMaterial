using UnityEngine;

public class DistanceShecker : MonoBehaviour
{
    [SerializeField] private GameObject startCollider;
    [SerializeField] private GameObject endCollider;
    
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Start()
    {
        Debug.Log($"Distance between {startCollider.name} and {endCollider.name} is {Vector3.Distance(startCollider.transform.position, endCollider.transform.position)} meters");
    }
    
    // Track time after collision with StartCollider and until collision with EndCollider
    private float collisionStartTime;
    private bool isCollidingWithStart = false;
    
    public void TriggerEnter(GameObject other)
    {
        Debug.Log($"Other is startCollider: {other.name == startCollider.name}");
        Debug.Log($"Other is endCollider: {other.name == endCollider.name}");
        
        if (other.name == startCollider.name && !isCollidingWithStart)
        {
            collisionStartTime = Time.time;
            isCollidingWithStart = true;
            Debug.Log($"Collided with {startCollider.name}. Starting timer.");
        }
        else if (other.name == endCollider.name && isCollidingWithStart)
        {
            float collisionEndTime = Time.time;
            float elapsedTime = collisionEndTime - collisionStartTime;
            isCollidingWithStart = false;
            Debug.Log($"Collided with {endCollider.name}. Elapsed time: {elapsedTime} seconds.");
        }
    }
}
