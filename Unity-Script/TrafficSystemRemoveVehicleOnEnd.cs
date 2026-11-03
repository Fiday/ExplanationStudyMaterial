using Gley.TrafficSystem;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
public class TrafficSystemRemoveVehicle : MonoBehaviour
{
    private IEnumerator checkVehicleOutOfMapCR;

    void OnEnable()
    {
        Events.OnWaypointReached += WaypointReached;
        checkVehicleOutOfMapCR = CheckVehicleOutOfMap();
        StartCoroutine(checkVehicleOutOfMapCR);
    }

    void OnDisable()
    {
        Events.OnWaypointReached -= WaypointReached;

        // Clean up the coroutine
        if (checkVehicleOutOfMapCR != null)
        {
            StopCoroutine(checkVehicleOutOfMapCR);
            checkVehicleOutOfMapCR = null;
        }
    }

    private void WaypointReached(int vehicleIndex, int waypointIndex, string data)
    {
        if (this.gameObject.name.Contains(vehicleIndex.ToString())) {
            //Debug.LogWarning("Despawned Vehicle | Index: '" + vehicleIndex + "', Waypoint: '" + waypointIndex + "'");
            API.RemoveVehicle(vehicleIndex);
        }
    }

    private IEnumerator CheckVehicleOutOfMap()
    {
        while (true)
        {
            yield return new WaitForSecondsRealtime(5.0f);
            if (this.transform.position.y < 0.0f)
            {
                API.RemoveVehicle(this.gameObject);
            }
        }
    }
    private void OnDestroy()
    {
        Events.OnWaypointReached -= WaypointReached;
    }
}