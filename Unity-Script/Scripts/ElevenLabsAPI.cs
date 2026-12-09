using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Networking;


public class ElevenLabsAPI : MonoBehaviour
{
    [SerializeField] private string voiceId;
    [SerializeField] private string apiUrl = "https://api.elevenlabs.io";
    public UnityEvent<AudioClip> AudioReceived;

    public void GetAudio(string text)
    {
        StartCoroutine(DoRequest(text));
    }

    // Set up a POST request to the ElevenLabs API according to https://elevenlabs.io/docs/api-reference/text-to-speech/convert
    IEnumerator DoRequest(string message)
    {
        var apiKey = Environment.GetEnvironmentVariable("ELEVENLABS_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Debug.LogError("Set ELEVENLABS_API_KEY before requesting speech.");
            yield break;
        }

        var postData = new TextToSpeechRequest
        {
            text = message,
            model_id = "eleven_monolingual_v1",
            voice_settings = new VoiceSettings
            {
                stability = 0,
                similarity_boost = 0,
                style = 0.5f,
                use_speaker_boost = true
            }
        };
        var json = JsonUtility.ToJson(postData);
        var uH = new UploadHandlerRaw(Encoding.ASCII.GetBytes(json));
        var url = $"{apiUrl}/v1/text-to-speech/{voiceId}";
        var request = new UnityWebRequest(url, "POST");
        request.uploadHandler = uH;
        request.downloadHandler = new DownloadHandlerAudioClip(url, AudioType.MPEG);
        request.SetRequestHeader("Content-Type", "application/json");
        request.SetRequestHeader("xi-api-key", apiKey);
        request.SetRequestHeader("Accept", "audio/mpeg");
        yield return request.SendWebRequest();

        if (request.result != UnityWebRequest.Result.Success)
        {
            Debug.LogError($"Error downloading audio: {request.error} from {url}");
            yield break;
        }

        AudioClip audioClip = ((DownloadHandlerAudioClip)request.downloadHandler).audioClip;
        AudioReceived.Invoke(audioClip);
        request.Dispose();
    }

    [Serializable]
    public class TextToSpeechRequest
    {
        public string text;
        public string model_id;
        public VoiceSettings voice_settings;
    }

    [Serializable]
    public class VoiceSettings
    {
        public int stability;
        public int similarity_boost;
        public float style;
        public bool use_speaker_boost;
    }
}