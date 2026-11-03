using System;
using System.Collections;
using System.IO;
using DefaultNamespace;
using UnityEngine;
using UnityEngine.Networking;

public class OpenAITTSPlayer : GlobalAccessible<OpenAITTSPlayer>
{
    public string backendUrl = "https://api.openai.com/v1/audio/speech";

    public AudioSource audioSource;

    public Action<(string, float)> OnPlayStart;

    public Action<(string  clipName,bool speakBool )> OnPlayEnd;

    private Coroutine CheckAudioEndCoroutine;

    public Action OnDoneGeneratingAudio;
    
    
    public bool Speakbool;


    protected override void Awake()
    {
        base.Awake();

        if (CheckAudioEndCoroutine != null)
        {
            StopCoroutine(CheckAudioEndCoroutine);
        }

        CheckAudioEndCoroutine = StartCoroutine(CheckAudioEnd());
    }

    private IEnumerator CheckAudioEnd()
    {
        while (true)
        {
            if (audioSource.clip && !audioSource.isPlaying && audioSource)
            {
                OnPlayEnd?.Invoke((audioSource.clip.name, Speakbool));
                audioSource.clip = null; // Clear the clip after playing
            }
            yield return new WaitForSeconds(0.5f); // Check every 0.5 seconds
        }
    }

    public void Speak(string text, string instruction, string filePath, bool playFile = true)
    {
        StartCoroutine(SpeakRoutine(text, instruction, filePath, playFile));
    }

    private IEnumerator SpeakRoutine(string text, string instruction, string filePath, bool playFile = true)
    {
        string json = JsonUtility.ToJson(new TTSRequest
        {
            model = "gpt-4o-mini-tts",
            input = text,
            voice = "marin",
            instructions = instruction
        });

        using var req = new UnityWebRequest(backendUrl, "POST");
        byte[] bodyRaw = System.Text.Encoding.UTF8.GetBytes(json);
        req.uploadHandler = new UploadHandlerRaw(bodyRaw);
        req.downloadHandler = new DownloadHandlerBuffer();
        req.SetRequestHeader("Authorization", "Bearer " + OpenAiConnection.apiKey);
        req.SetRequestHeader("Content-Type", "application/json");

        yield return req.SendWebRequest();

        if (req.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("TTS request failed: " + req.error + "\n" + req.downloadHandler.text);
            yield break;
        }

        byte[] audioBytes = req.downloadHandler.data;


        File.WriteAllBytes(filePath, audioBytes);

        if (playFile)
        {
            yield return SpeakFromFile(filePath, playFile, text);
        }

        OnDoneGeneratingAudio?.Invoke();

        Debug.Log("Audio saved to: " + filePath);
    }

    public IEnumerator SpeakFromFile(string filePath, bool playFile, string text = "")
    {
        using var audioReq = UnityWebRequestMultimedia.GetAudioClip("file://" + filePath, AudioType.MPEG);
        yield return audioReq.SendWebRequest();

        if (audioReq.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError("Audio load failed: " + audioReq.error);
            yield break;
        }

        AudioClip clip = DownloadHandlerAudioClip.GetContent(audioReq);

        if (!audioSource)
            audioSource = gameObject.AddComponent<AudioSource>();

        audioSource.clip = clip;

        if (playFile)
        {
            Speakbool = true;
            OnPlayStart?.Invoke((text, audioSource.clip.length));
            audioSource.Play();
        }
        else
        {
            Speakbool = false;
        }
    }

    [Serializable]
    private class TTSRequest
    {
        public string model;
        public string input;
        public string voice;
        public string instructions;
    }
}