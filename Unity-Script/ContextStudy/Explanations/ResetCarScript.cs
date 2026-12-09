using System.Collections;
using UnityEngine;

public class ResetCarScript : MonoBehaviour
{
    private Vector3 lastCarPosition;
    private Quaternion lastCarRotation;

    private Vector3 startCarPosition;
    private Quaternion startCarRotation;
    
    private float resetYHight = 250.0f;

    private Rigidbody carRB;

    void Start()
    {
        StartCoroutine(CheckOutOfMap());
        carRB = GetComponent<Rigidbody>();
        startCarPosition = GetComponent<Transform>().position;
        startCarRotation = GetComponent<Transform>().rotation;
        lastCarPosition = GetComponent<Transform>().position;
        lastCarRotation = GetComponent<Transform>().rotation;
    }

    void Update()
    {
        if (Input.GetKey(KeyCode.Backspace) && Input.GetKeyDown(KeyCode.R))
        {
            StartCoroutine(ResetCarToStart());
        }
        else if (Input.GetKeyDown(KeyCode.R))
        {
            ResetPlayerCar();
        }
    }

    private IEnumerator ResetCarToStart()
    {
        carRB.freezeRotation = true;
        carRB.isKinematic = true;

        GetComponent<Transform>().SetPositionAndRotation(startCarPosition, startCarRotation);

        WaitAndUnfreezeCar();
        yield return null;
    }

    private IEnumerator CheckOutOfMap()
    {
        int roadLayerMask = LayerMask.GetMask("RoadLayer");

        while (true)
        {
            if (Physics.Raycast(transform.position + Vector3.up, Vector3.down, out RaycastHit raycast, 2.0f,
                    roadLayerMask))
            {
                lastCarPosition = transform.position + (Vector3.up * 2.0f);
                lastCarRotation = transform.rotation;
            }

            if (GetComponent<Transform>().position.y <= resetYHight)
            {
                ResetPlayerCar();
            }

            yield return new WaitForSecondsRealtime(2f);
        }
    }
    
    private void WaitAndUnfreezeCar()
    {
        StartCoroutine(WaitAndUnfreezeCarCoroutine());
    }

    private IEnumerator WaitAndUnfreezeCarCoroutine()
    {
        yield return new WaitForSecondsRealtime(0.75f);
        carRB.freezeRotation = false;
        carRB.isKinematic = false;
    }


    private void ResetPlayerCar()
    {
        carRB.freezeRotation = true;
        carRB.isKinematic = true;
        
        GetComponent<Transform>().SetPositionAndRotation(lastCarPosition, lastCarRotation);
        WaitAndUnfreezeCar();
    }
}