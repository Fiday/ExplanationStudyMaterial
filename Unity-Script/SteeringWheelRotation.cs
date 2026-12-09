using UnityEngine;

public class SteeringWheelRotation : MonoBehaviour
{
    [SerializeField] private RCC_CarControllerV4 carController;
    public bool TakeFromRCC = true;

    public float steerAngle;


    private void Update()
    {
        transform.SetLocalPositionAndRotation(transform.localPosition,
            TakeFromRCC
                ? Quaternion.Euler(new Vector3(-carController.steerInput * 540.0f, 180.0f, 0))
                : Quaternion.Euler(new Vector3(-steerAngle * 540.0f, 180.0f, 0)));
    }
}