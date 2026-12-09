using System;
using System.Collections;
using UnityEngine;
using Object = UnityEngine.Object;


namespace Utils
{
    public static class Utils
    {
        public static IEnumerator RunAfterFrames(int frameCount, Action action)
        {
            for (int i = 0; i < frameCount; i++)
            {
                yield return null;
            }

            action();
        }
        
        public static void RunAfterFramesCoroutine(int frameCount, Action action)
        {
            // inline coroutine runner
            HelperMB tempMonoBehaviour = new GameObject("TempCoroutineRunner").AddComponent<HelperMB>();
            tempMonoBehaviour.StartCoroutine(RunAfterFrames(frameCount, action));
        }
        
        
        
        public static void RunAfterSeconds(float seconds, Action action)
        {
            // inline coroutine runner
            HelperMB tempMonoBehaviour = new GameObject("TempCoroutineRunner").AddComponent<HelperMB>();
            tempMonoBehaviour.StartCoroutine(RunAfterSecondsCoroutine(seconds, action, tempMonoBehaviour));
        }

        private static IEnumerator RunAfterSecondsCoroutine(float seconds, Action action, HelperMB tempMonoBehaviour)
        {
            yield return new WaitForSeconds(seconds);
            action();
            Object.Destroy(tempMonoBehaviour.gameObject);
        }
    }

    public class HelperMB : MonoBehaviour
    {
    }
}