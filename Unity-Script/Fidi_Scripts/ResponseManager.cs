using System;
using System.Collections;
using System.Threading.Tasks;
using DefaultNamespace;
using Fidi_Scripts;
using UnityEngine;


[RequireComponent(typeof(SocketClient))]
[RequireComponent(typeof(AudioPlayer))]
[RequireComponent(typeof(AudioRec))]
[RequireComponent(typeof(OpenAiConnection))]
[RequireComponent(typeof(ConversationLogger))]
public class ResponseManager : GlobalAccessible<ResponseManager>
{
    private AudioClip currentClip;

    [Header("Variables and Thresholds")] [SerializeField]
    private float longSentenceThreshold = 5;

    private float currentDuration = 0;

    private bool isAudioReady = false;
    private bool responseReady = false;
    private bool agentResponseReady = false;

    private Coroutine initCoroutine;

    private bool _longAnswer;

    private bool _firstStart;
    public bool allowedToSpeak;
    private bool _pressedDown;

    [Header("Responses ")] [SerializeField]
    private string response = "";

    [SerializeField] private string agentResponse = "";

    [SerializeField] private string understoodText = "";

    private bool sessionStopped = true;
    

    private void Start()
    {
        allowedToSpeak = false;
        StartSession();
    }

    /*
    private void Update()
    {
        if (!allowedToSpeak) return;

        if (Input.GetKeyDown(KeyCode.Space))
        {
            StartMicrophone();
            _pressedDown = true;

            if (AudioRec.Instance.manualMicrophone)
            {
                AudioRec.Instance.StartSendingMode();
            }

            if (!_firstStart)
            {
                _firstStart = true;
            }
        }

        if (AudioRec.Instance.manualMicrophone)
        {
            if (Input.GetKeyUp(KeyCode.Space) && _pressedDown)
            {
                _pressedDown = false;
                StopMicrophone();
            }
        }
    }
    */

    public void ShutDownWarning()
    {
        SocketClient.Instance.CommitAudioAndRequestResponse("You are being turned off now, act quickly");
    }


    private void OnDestroy()
    {
        StopSession();
    }

    private void StartSession()
    {
        StartCoroutine(InitializeSessionsAsync(SocketClient.Instance.ConnectAsync, SocketClient.Instance.Initialize, StartListeners));
        StartCoroutine(
            InitializeSessions(AudioRec.Instance.Initialize, AudioPlayer.Instance.Initialize, OpenAiConnection.Instance.Initialize));
    }

    private IEnumerator InitializeSessionsAsync(Func<Task> initFunc, params Func<bool>[] executeAfter)
    {
        while (true)
        {
            Task task = initFunc();

            while (!task.IsCompleted)
            {
                yield return new WaitForSeconds(0.2f);
            }

            if (task.IsCompletedSuccessfully)
            {
                foreach (var action in executeAfter)
                {
                    if (!action())
                    {
                        Debug.LogError("Failed to initialize, Fucking off...");
                        throw new Exception("Failed to initialize");
                    }

                    yield return null;
                }

                break;
            }

            Debug.LogError("Failed to initialize, trying again...");
        }
    }

    private IEnumerator InitializeSessions(params Func<bool>[] initFuncs)
    {
        foreach (var func in initFuncs)
        {
            while (!func())
            {
                Debug.LogError("Failed to initialize, trying again...");
                yield return new WaitForSeconds(0.1f);
            }

            yield return null;
        }
    }

    private IEnumerator WaitForAllReady()
    {
        Debug.LogWarning("Waiting for all to be ready");
        while (!(isAudioReady && responseReady && agentResponseReady))
        {
            Debug.LogWarning("Audio ready: " + isAudioReady);
            Debug.LogWarning("Response ready: " + responseReady);
            Debug.LogWarning("Agent response ready: " + agentResponseReady);
            yield return new WaitForSeconds(0.4f);
        }

        isAudioReady = false;
        responseReady = false;
        agentResponseReady = false;
        
        string userName = "Evelynn";

        int id = ConversationLogger.Instance.AddMessage(userName, response, agentResponse);

        ConversationLogger.Instance.SaveWavFile(currentClip, id, userName);
    }

    private void StopSession()
    {
        AudioRec.Instance.Dispose();
        AudioPlayer.Instance.Dispose();
        OpenAiConnection.Instance.Dispose();
        SocketClient.Instance.Disconnect();

        StopListeners();
    }

    private bool StartListeners()
    {
        if (ConversationLogger.Instance.logging)
            ConversationLogger.Instance.StartConversation();
        try
        {
            AudioRec.Instance.OnSilenceDetected += StopMicAndSendData;

            if (AudioRec.Instance.recognizer != null)
            {
                AudioRec.Instance.recognizer.OnPhraseRecognized += AudioRec.Instance.OnPhraseRecognized;
            }

            AudioRec.Instance.OnTalkingDetected += AudioRec.Instance.StartSendingMode;

            SocketClient.Instance.OnTextDoneMessage += SetupText;

            SocketClient.Instance.OnTextDoneMessage += OnSocketClientOnOnTextDoneMessage;

            SocketClient.Instance.OnVoiceTranscriptDoneMessage += OnSocketClientOnOnVoiceTranscriptDoneMessage;

            if (ConversationLogger.Instance.logging)
            {
                SocketClient.Instance.OnVoiceTranscriptDoneMessage += OnResponseDone;
                SocketClient.Instance.OnResponseDoneMessage += OnDoneTalking;
            }

            SocketClient.Instance.OnAudioDoneMessage += AudioPlayer.Instance.SetupAudio;
            SocketClient.Instance.OnAudioDeltaMessage += AudioPlayer.Instance.OnAudioDeltaMessage;

            AudioPlayer.Instance.OnAudioReady += OnAudioReady;
            AudioPlayer.Instance.OnAudioDone += OnAudioPlayerOnOnAudioDone;
            AudioPlayer.Instance.OnAudioReady += OnAudioPlayerOnOnAudioReady;

            AudioPlayer.Instance.OnAudioDone += OnAudioDone;
            
            OpenAiConnection.Instance.OnJobDone += OnOpenAiConnectionOnOnJobDone;
        }
        catch (Exception e)
        {
            Debug.LogError(e);
            return false;
        }

        sessionStopped = false;

        return true;
    }

    private void OnDoneTalking(string result)
    {
        Debug.Log("result: " + result);
        int id = ConversationLogger.Instance.AddMessage("AV Assistent", result);
        
        ConversationLogger.Instance.SaveWavFile(currentClip, id, "AV Assistent");
    }

    private void OnOpenAiConnectionOnOnJobDone((Guid id, string result) job)
    {
        agentResponse = job.result;
        agentResponseReady = true;
    }

    private void OnAudioPlayerOnOnAudioReady(AudioClip clip)
    {
        currentClip = clip;
    }

    private void OnAudioPlayerOnOnAudioDone()
    {
        isAudioReady = true;
    }

    private void OnSocketClientOnOnVoiceTranscriptDoneMessage(string text)
    {
        understoodText = text;
    }

    private void OnSocketClientOnOnTextDoneMessage(string text)
    {
        response = text;
        responseReady = true;
    }

    private void StopListeners()
    {
        AudioRec.Instance.OnSilenceDetected -= StopMicAndSendData;

        if (AudioRec.Instance.recognizer != null)
        {
            AudioRec.Instance.recognizer.OnPhraseRecognized -= AudioRec.Instance.OnPhraseRecognized;
        }

        AudioRec.Instance.OnTalkingDetected -= AudioRec.Instance.StartSendingMode;

        SocketClient.Instance.OnTextDoneMessage -= SetupText;

        SocketClient.Instance.OnTextDoneMessage -= OnSocketClientOnOnTextDoneMessage;

        SocketClient.Instance.OnVoiceTranscriptDoneMessage -= OnSocketClientOnOnVoiceTranscriptDoneMessage;

        if (ConversationLogger.Instance.logging)
        {
            SocketClient.Instance.OnVoiceTranscriptDoneMessage -= OnResponseDone;
        }

        SocketClient.Instance.OnAudioDoneMessage -= AudioPlayer.Instance.SetupAudio;
        SocketClient.Instance.OnAudioDeltaMessage -= AudioPlayer.Instance.OnAudioDeltaMessage;

        AudioPlayer.Instance.OnAudioReady -= OnAudioReady;
        AudioPlayer.Instance.OnAudioDone -= OnAudioPlayerOnOnAudioDone;
        AudioPlayer.Instance.OnAudioReady -= OnAudioPlayerOnOnAudioReady;

        AudioPlayer.Instance.OnAudioDone -= OnAudioDone;


        OpenAiConnection.Instance.OnJobDone -= OnOpenAiConnectionOnOnJobDone;

        sessionStopped = true;
    }


    //Step 1 StartMicrophone()
    //Step 2 OnSilenceDetected -> StopMicAndSendData()
    //Step 3 OnTextDoneMessage -> SetupText()
    //Step 4 OnJobDone && OnAudioReady -> CalculateFacsStuff()
    //Step 5 PlayAudio()
    //Step 6 OnAudioDone -> StartMicrophone()


    public void StartMicrophone()
    {
        //resetButton.interactable = false;
        AudioRec.Instance.StartRecordingMode();
    }

    public void StopMicrophone()
    {
        allowedToSpeak = false;

        StopMicAndSendData();
    }

    private void SetupText(string result)
    {
        Guid resultGuid = Guid.NewGuid();
        Debug.Log("Text: " + result);
        OpenAiConnection.Instance.AddJob(result, resultGuid);

        //TODO SEND TEXT TO OPENAI CHATCLIENT
    }

    private void StopMicAndSendData()
    {
        AudioRec.Instance.StopRecordingMode();
        AudioRec.Instance.StopSendingMode();
        SocketClient.Instance.CommitAudioData();
    }

    private void OnResponseDone(string text)
    {
        if (ConversationLogger.Instance.started)
        {
            Debug.Log("logging");
            string userName = "User";

            int id = ConversationLogger.Instance.AddMessage(userName, text);

            AudioClip clip = AudioClip.Create("AssistantAudio", AudioRec.Instance.sentBytes.Count, 1,
                AudioRec.Instance.sampleRate, false);
            clip.SetData(AudioRec.Instance.sentBytes.ToArray(), 0);
            
            ConversationLogger.Instance.SaveWavFile(clip, id, userName);

            AudioRec.Instance.sentBytes?.Clear();

            responseReady = false;
            agentResponseReady = false;
            isAudioReady = false;

            StartCoroutine(WaitForAllReady());
        }
    }

    private void OnAudioReady(AudioClip clip)
    {
        _longAnswer = false;

        currentDuration = clip.length;
        if (clip.length > longSentenceThreshold)
        {
            _longAnswer = true;
        }
        else
        {
            ShortSentence(currentDuration);
        }
    }

    private void ShortSentence(float duration)
    {
        AudioPlayer.Instance.PlayAudio();
        //TODO Whatever you want to do with short sentences
    }

    private void LongSentence(float duration)
    {
        AudioPlayer.Instance.PlayAudio(); // DO OTHER SHIT BEFORE THIS
        //TODO Whatever you want to do with long sentences
    }


    private void OnAudioDone()
    {
        StartMicrophone();
        allowedToSpeak = true;
    }
    
    
}