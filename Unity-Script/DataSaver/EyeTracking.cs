using System;
using System.Collections.Generic;
using DefaultNamespace;
using eyelogic;
using TMPro;
using UnityEngine;

namespace DataSaver
{
    public class EyeTracking : MonoBehaviour
    {
        [SerializeField] private bool showCircle = true;

        // public CircleOverlay circleOverlay;
        [SerializeField] private ObjectMover objectMover;
        EyeImageClient eyeClient;
        GazeSample lastSample = null;
        [SerializeField] private TextMeshProUGUI statusText;

        CircleBuffer<Vector2> gazePoints = new(30);

        void Start()
        {
            // Draw a red circle at (x=800, y=450), radius 60px, thickness 6px
            //c1 = circleOverlay.DrawCircle(800f, 450f, 60f, 6f, Color.red);
            eyeClient = new EyeImageClient
            {
                eyeTracking = this
            };
            if (!eyeClient.Run())
            {
                Debug.LogError("EyeImageClient failed to start");
                //stop application
                Application.Quit();
            }
        }

        private void OnApplicationQuit()
        {
            eyeClient.Stop();
        }

        private void OnValidate()
        {
            objectMover.gameObject.SetActive(showCircle);
        }

        private void Update()
        {
            if (showCircle && objectMover && lastSample != null)
            {
                // Move circle to new gaze position
                var x = (float)lastSample.porRaw.x;
                var y = Screen.height - (float)lastSample.porRaw.y; // invert
                if (x < 0 || x > Screen.width || y < 0 || y > Screen.height)
                {
                    // out of screen, hide circle
                    //c1.gameObject.SetActive(false);
                    objectMover.Move(-1000, -1000); // move out of screen
                }
                else
                {
                    //c1.gameObject.SetActive(true);
                    //circleOverlay.MoveCircle(c1, x, y);
                    gazePoints.Add(new Vector2(x, y));

                    Vector2 avgPoint = gazePoints.Average();


                    objectMover.LerpTo(avgPoint);
                    statusText.text = $"X: {avgPoint.x:0} \nY: {Screen.height - avgPoint.y:0}";
                }
            }
        }


        //This isn't called in the main thread, so we cant do any Unity stuff here, save the sample and use it in Update
        public void OnGazeSample(GazeSample sample)
        {
            lastSample = sample;
        }
    }
}