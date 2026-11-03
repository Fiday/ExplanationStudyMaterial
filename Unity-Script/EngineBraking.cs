using UnityEngine;

public class EngineBraking : MonoBehaviour
{
    RCC_CarControllerV4 playerCar;
    Rigidbody carRB;

    void Start()
    {
        playerCar = this.GetComponent<RCC_CarControllerV4>();   
        carRB = this.GetComponent<Rigidbody>();
    }
    void FixedUpdate()
    {
        if (playerCar.throttleInput == 0.0f)
        {
            carRB.linearDamping = 0.01f + 0.14f * (playerCar.engineRPM / playerCar.maxEngineRPM) / (playerCar.currentGear + 1);
            if (playerCar.NGear)
            {
                carRB.linearDamping = 0.01f;
            }
        }
        else
        {
            carRB.linearDamping = 0.01f;
        }
    }
}
