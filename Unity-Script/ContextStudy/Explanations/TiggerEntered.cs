using System;
using UnityEngine;

public class TiggerEntered : MonoBehaviour
{
   DistanceShecker distanceShecker;
   GameObject player;
   
    private void Start()
    {
            distanceShecker = FindFirstObjectByType<DistanceShecker>();
            if (distanceShecker == null)
            {
                Debug.LogError("DistanceShecker not found in the scene!");
                return;
            }
        
        player = distanceShecker.gameObject;
    }

    private void OnTriggerEnter(Collider other)
    {
        Debug.Log("Trigger entered by: " + other.gameObject.name);
        if (other.gameObject == player)
        {
            distanceShecker.TriggerEnter(gameObject);
        }
    }
}