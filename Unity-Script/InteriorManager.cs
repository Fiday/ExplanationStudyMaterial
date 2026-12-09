using System;
using TMPro;
using UnityEngine;

public class InteriorManager : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI SpeedText;
    [SerializeField] private TextMeshProUGUI GearText;
    private RCC_CarControllerV4 carController;

    public string CurrentGear => GearText.text;
    public string CurrentSpeed => SpeedText.text;


    private void Awake()
    {
        carController = GetComponent<RCC_CarControllerV4>();
        if (carController == null)
        {
            Debug.LogError("RCC_CarControllerV4 component not found on the GameObject.");
        }
    }

    private void OnEnable()
    {
        carController.OnGearSwitch += SetGear;
        carController.OnSpeedChanged += SetSpeed;
    }

    private void OnDisable()
    {
        carController.OnGearSwitch -= SetGear;
        carController.OnSpeedChanged -= SetSpeed;
    }
    
    public void SetSpeedText(string speedText)
    {
        SpeedText.text = speedText;
    }
    
    public void SetGearText(string gearText)
    {
        GearText.text = gearText;
    }


    public void SetSpeed(int speed)
    {
        SpeedText.text = speed + " <sub>km/h</sub>";
    }

    public void SetGear(int gear, bool isNeutral = false, bool isReverse = false)
    {
        if (isNeutral)
        {
            GearText.text = "N";
            return;
        }

        if (isReverse)
        {
            GearText.text = "R";
            return;
        }

        GearText.text = (gear + 1).ToString(); 
    }
}