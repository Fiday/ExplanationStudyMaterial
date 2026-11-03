using System.Collections;
using System.IO;
using System.Linq;
using ContextStudy;
using ContextStudy.Explanations;
using ContextStudy.RecordingSetup.Managers;
using Fidi_Scripts;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class StudyStartupUi : UiPanel<StudyStartupUi>
{
    [SerializeField] public TMP_InputField participantIdInput;
    [SerializeField] private Button submitButton;
    [SerializeField] private Button germanButton;
    [SerializeField] private Button englishButton;
    [SerializeField] private GameObject readySymbol;

    protected override void AddListeners()
    {
        submitButton.onClick.RemoveAllListeners();
        submitButton.onClick.AddListener(SetParticipantId);

        germanButton.onClick.AddListener(() =>
        {
            SessionManager.Instance.Language = "DE";
            germanButton.interactable = false;
            englishButton.interactable = true;
        });
        englishButton.onClick.AddListener(() =>
        {
            SessionManager.Instance.Language = "EN";
            germanButton.interactable = true;
            englishButton.interactable = false;
        });


        //participantIdInput.onSubmit.AddListener(delegate { SetParticipantId(); });
    }

    protected override void RemoveListeners()
    {
        submitButton.onClick.RemoveAllListeners();
        //participantIdInput.onSubmit.RemoveListener(delegate { SetParticipantId(); });
    }

    public override void Show()
    {
        base.Show();
        readySymbol.SetActive(false);

        if (SessionManager.Instance.ReplayMode)
        {
            submitButton.interactable = false;

            //count files in the P0 folder in the recordings folder and set the participant id input field to P_(number of files in the folder). This is because each replay session creates a new file, so this way we can easily set the participant id to the next session we want to replay without having to manually check which sessions have been replayed already.

            participantIdInput.text = (Directory.GetFiles(GameManager.Instance.RecordPath + "/P_0/session1_scenario1/ratings")
                .Count(f => f.EndsWith("ratings.csv")) + 1).ToString();

            RecReplayManager.Instance.OnLoad();
        }

        //PauseGame();
    }


    private IEnumerator StartWhenReady()
    {
        yield return new WaitUntil(() => RecReplayManager.Instance.isLoaded);
        Debug.Log("Replay loaded");
        participantIdInput.text = "P_0";
        SetParticipantId();
    }


    public void PauseGame()
    {
        Time.timeScale = 0f;
    }

    public void ResumeGame()
    {
        Time.timeScale = 1f;
    }

    public void ShowReadySymbol()
    {
        readySymbol.SetActive(true);
        submitButton.interactable = true;
    }

    public void SetParticipantId()
    {
        string participantId = "P_0"; //participantIdInput.text;


        if (string.IsNullOrEmpty(participantId))
        {
            Debug.LogError("Participant ID cannot be empty!");
            return;
        }

        if (participantId == "all")
        {
            SessionManager.Instance.GenerateForAllMissing = true;
            SessionManager.Instance.StartStudyForAll();
            Hide();
            ResumeGame();
            return;
        }


        if (!SessionManager.Instance.SetCurrentUserByParticipantId(participantId))
        {
            Debug.LogError("Failed to set current user with participant ID: " + participantId);
            return;
        }

        if (SessionManager.Instance.StartStudy())
        {
            ExplanationOrchestrator.Instance.StartUp();
            if (SessionManager.Instance.ReplayMode)
            {
                RecReplayManager.Instance.OnStart();
                TimeSeriesManager.Instance.StartRecorders();
            }

            Hide();
        }
    }
}