using System.Collections;
using System.Collections.Generic;
using ContextStudy.RecordingSetup.Managers;
using UnityEngine;

public class DemoShow : MonoBehaviour
{
    [SerializeField] private float StartTime;

    [SerializeField] private float EndTime;

    [SerializeField] private GameObject EndUI;

    public void StartDemo()
    {
        StartCoroutine(DemoSequence());
    }

    private IEnumerator DemoSequence()
    {
        EndUI.SetActive(false);
        
        yield return new WaitWhile(() => TimeGiver.Instance.GetCurrentTime() <= EndTime);
        TimeGiver.Instance.SetTimeScale(0f);
        EndUI.SetActive(true);
    }
    
    
}