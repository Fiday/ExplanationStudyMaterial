using DefaultNamespace;
using UnityEngine;
using Utils;

namespace DrivingAgent.Road
{
    public class RoadSegment : MonoBehaviour
    {
        [field: SerializeField, Header("Overhead Sign")]
        public OverheadSign OverheadSign { get; set; }

        [field: SerializeField, Header("Speed Sign")]
        public SpeedSign SpeedSign { get; set; }

        public void PlaceRoadSign()
        {
            OverheadSign.gameObject.SetActive(true);

            Lane previousLane = RoadManager.Instance.previousLane;

            Lane lane = OverheadSign.RandomSigns(previousLane);

            RoadManager.Instance.previousLane = RoadManager.Instance.currentLane;
            RoadManager.Instance.currentLane = lane;
        }

        public void PlaceSpeedSign(int speed)
        {
            //Get Random Position for Speed Sign
            //int newZPosition = (int)Random.Range(10f, RoadLength - (RoadLength * 0.1f));
        
            SpeedSign.gameObject.SetActive(true);
        
           RoadManager.Instance.previousSpeedSignSpeed = RoadManager.Instance.currentSpeedSignSpeed;
           RoadManager.Instance.currentSpeedSignSpeed = speed;

            SpeedSign.SetSpeedText(speed);
        }

        public void Reset()
        {
            //Reset Signs
            SpeedSign.Reset();
            OverheadSign.Reset();
        }
    }
}