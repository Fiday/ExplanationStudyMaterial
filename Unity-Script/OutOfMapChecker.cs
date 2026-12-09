using System.Collections;
using UnityEngine;

public class OutOfMapChecker : MonoBehaviour
{
    private Vector3 lastCarPosition;
    private Quaternion lastCarRotation;

    private Vector3 startCarPosition;
    private Quaternion startCarRotation;

    private Rigidbody carRB;

    void Start()
    {
        StartCoroutine(CheckOutOfMap());
        carRB = this.GetComponent<Rigidbody>();
        startCarPosition = this.GetComponent<Transform>().position;
        startCarRotation = this.GetComponent<Transform>().rotation;
        lastCarPosition = this.GetComponent<Transform>().position;
        lastCarRotation = this.GetComponent<Transform>().rotation;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            StartCoroutine(ResetCarToStart());
        }
    }

    private IEnumerator ResetCarToStart()
    {
        carRB.freezeRotation = true;
        carRB.isKinematic = true;

        carRB.angularVelocity = Vector3.zero;
        carRB.linearVelocity = Vector3.zero;

        this.GetComponent<Transform>().SetPositionAndRotation(startCarPosition, startCarRotation);

        yield return new WaitForSecondsRealtime(0.5f);
        carRB.freezeRotation = false;
        carRB.isKinematic = false;
        yield return new WaitForSecondsRealtime(4.5f);
    }

    private IEnumerator CheckOutOfMap()
    {
        while (true)
        {
            RaycastHit raycast;
            if (Physics.Raycast(this.GetComponent<Transform>().position, Vector3.down, out raycast, 2.5f))
            {
                if (raycast.collider.gameObject.GetComponent<MeshCollider>() != null && raycast.collider.gameObject.transform.position.y >= -200.0f)
                {
                    lastCarPosition = this.GetComponent<Transform>().position + Vector3.up * 3.0f;
                    lastCarRotation = this.GetComponent<Transform>().rotation;
                }
            }
            if (this.GetComponent<Transform>().position.y <= -250.0f)
            {
                ResetPlayerCar();
            }
            yield return new WaitForSecondsRealtime(0.5f);
            carRB.freezeRotation = false;
            carRB.isKinematic = false;
            yield return new WaitForSecondsRealtime(4.5f);
        }
    }

    private void ResetPlayerCar()
    {
        carRB.freezeRotation = true;
        carRB.isKinematic = true;

        carRB.angularVelocity = Vector3.zero;
        carRB.linearVelocity = Vector3.zero;

        this.GetComponent<Transform>().SetPositionAndRotation(lastCarPosition, lastCarRotation);
    }
}
