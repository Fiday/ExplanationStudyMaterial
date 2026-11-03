using System;
using ContextStudy;
using DefaultNamespace;
using UnityEngine;

public class StudyManager : GlobalAccessible<StudyManager>
{
    [SerializeField] private StudyStartupUi startupUi;


    protected override void Awake()
    {
        base.Awake();
        if (startupUi == null)
        {
            Debug.LogError("StudyManager: no startup UI assigned!");
        }
    }

    private void Start()
    {
        if (startupUi != null)
        {
            startupUi.Show();
        }
        
    }
}