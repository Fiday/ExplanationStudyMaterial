using System;
using System.Collections;
using ContextStudy.RecordingSetup.Recorders;
using UnityEngine;

namespace ContextStudy.Explanations
{
    public class CarHumGenerator : MonoBehaviour
    {
        [SerializeField] private AudioSource carHumAudioSource;
        [SerializeField] private AudioClip carHumClip;
        [SerializeField] private float minVolume = 0.01f;
        [SerializeField] private float maxVolume = 0.4f;
        [SerializeField] private float volumeChangeSpeed = 1f;

        [SerializeField] private float minPitch = 0.5f;

        [SerializeField] private float maxPitch = 2f;


        [SerializeField] private float minRPM = 800f;
        [SerializeField] private float maxRPM = 6000f;


        [SerializeField] private AnimationCurve rpmPitchCurve;

        [SerializeField] private float currentRPM = 0f;

        [SerializeField] private AudioListener audioListener;
        [SerializeField] private float currentAudioListenerVolume;

        [SerializeField] RCC_CarControllerV4 carController;

        [SerializeField] private CarMotionPlayer _player;
 
        Coroutine volumeCoroutine;

        public void SetRPM(float rpm)
        {
            currentRPM = rpm;
        }

        public void Update()
        {
            SetRPM(_player.currentRPM);
            //SetRPM(.engineRPM);
        }

        private void OnDisable()
        {
            if (volumeCoroutine != null)
            {
                StopCoroutine(volumeCoroutine);
            }
        }

        private void Start()
        {
            if (volumeCoroutine != null)
            {
                StopCoroutine(volumeCoroutine);
            }

            carHumAudioSource.volume = minVolume;

            carHumAudioSource.clip = carHumClip;
            carHumAudioSource.loop = true;
            carHumAudioSource.Play();

            volumeCoroutine = StartCoroutine(AdjustPitch());
        }

        private IEnumerator AdjustPitch()
        {
            while (true)
            {
                float targetVolume = Mathf.Lerp(minVolume, maxVolume, (currentRPM - minRPM) / maxRPM);
                carHumAudioSource.volume = Mathf.MoveTowards(carHumAudioSource.volume, targetVolume,
                    volumeChangeSpeed * Time.deltaTime);

                float evaluatedPitch = rpmPitchCurve.Evaluate((currentRPM - minRPM) / maxRPM);

                carHumAudioSource.pitch = Mathf.Lerp(minPitch, maxPitch, evaluatedPitch);


                yield return new WaitForSeconds(0.1f);
            }
        }
    }
}