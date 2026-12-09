using System;
using System.Collections.Generic;
using System.Linq;
using DefaultNamespace;
using DrivingAgent.Road;
using UnityEngine;
using Utils;

namespace DrivingAgent
{
    public class RoadManager : GlobalAccessible<RoadManager>
    {
        // Spawn speedsign probability 
        [SerializeField] private float speedSignSpawnProbability = 0.3f; // 30% chance to spawn a speed sign

        // Distance between speed signs
        [SerializeField] private int roadSegments = 25; // Minimum distance

        [SerializeField] private float laneChangeProbability = 0.5f; // 50% chance to change lane

        [SerializeField] private int roadSegementsBeforeLaneChangeSign = 31; // Minimum distance between lane changes


        public Lane previousLane = Lane.Center;
        public Lane currentLane = Lane.Center;

        public int previousSpeedSignSpeed = 100;
        public int currentSpeedSignSpeed = 100;
        public List<int> possibleSpeeds = new() { 100, 110, 120, 130 };


        public Queue<RoadSegment> RoadSegments { get; set; } = new();

        public int SegmentsSinceLastSign { get; set; } = 0;
        public int SegmentsSinceLastSpeedSign { get; set; } = 0;

        public int RoadSegmentCount { get; set; } = 200; //meters

        public void AddSegment(RoadSegment roadSegment)
        {
            RoadSegments.Enqueue(roadSegment);
            if (RoadSegments.Count > RoadSegmentCount)
            {
                RoadSegments.Dequeue();
            }

            bool signPlaced = CheckIfPlaceSigns(roadSegment);
            if (signPlaced)
            {
                SegmentsSinceLastSign = 0;
            }
            else
            {
                SegmentsSinceLastSign++;
            }

            bool speedSignPlaced = CheckIfPlaceSpeedSign(roadSegment);
            if (speedSignPlaced)
            {
                SegmentsSinceLastSpeedSign = 0;
            }
            else
            {
                SegmentsSinceLastSpeedSign++;
            }
        }

        private bool CheckIfPlaceSpeedSign(RoadSegment roadSegment)
        {
            if (SegmentsSinceLastSpeedSign >= roadSegments) // Ensure minimum distance
            {
                if (UnityEngine.Random.value < speedSignSpawnProbability)
                {
                    // Determine new speed sign speed
                    // Remove current and previous speeds to avoid repetition
                    possibleSpeeds.Remove(currentSpeedSignSpeed);
                    possibleSpeeds.Add(previousSpeedSignSpeed);

                    int newSpeed = possibleSpeeds[UnityEngine.Random.Range(0, possibleSpeeds.Count)];

                    roadSegment.PlaceSpeedSign(newSpeed);
                    return true;
                }
            }

            return false;
        }

        private bool CheckIfPlaceSigns(RoadSegment roadSegment)
        {
            if (SegmentsSinceLastSign >= roadSegementsBeforeLaneChangeSign) // Ensure minimum distance
            {
                if (UnityEngine.Random.value < laneChangeProbability)
                {
                    roadSegment.OverheadSign.gameObject.SetActive(true);

                    roadSegment.PlaceRoadSign();
                    
                    return true;
                }
            }

            return false;
        }
    }
}