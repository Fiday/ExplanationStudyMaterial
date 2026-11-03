using System.IO;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Audio;

public class VoiceInterface : MonoBehaviour
{
    public string text;
    public AudioSource audioSource;
    public ElevenLabsAPI tts;

    public const float COMPLEXITY_THRESHOLD = 1f;

    [Range(0, 1)]
    public float sceneComplexity = 0f;

    private string story, story_easy_read;
    private string[] storyLines, storyEasyReadLines;
    private int lineIndex = 0;

    void Start()
    {
        // Parse the text files into arrays of lines
        story = ReadFile(Application.streamingAssetsPath + "/assets/frankenstein.txt");
        story_easy_read = ReadFile(Application.streamingAssetsPath + "/assets/frankenstein_easy_read.txt");

        storyLines = story.Split(new[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);
        storyEasyReadLines = story_easy_read.Split(new[] { '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries);

        if (storyLines.Length != storyEasyReadLines.Length)
        {
            Debug.LogWarning("The number of lines in the story and easy read version do not match.");
        }

  
        
        

        // Add the PlayClip handler to the ElevenLabsAPI script
        tts.AudioReceived.AddListener(PlayClip);

        // Start reading the story
        StartCoroutine(ReadStory());
    }

    private void PlayClip(AudioClip clip)
    {
        audioSource.clip = clip;
        audioSource.Play();
        audioReady = true;
    }

    private string ReadFile(string filePath)
    {
        if (File.Exists(filePath))
        {
            return File.ReadAllText(filePath);
        }
        else
        {
            Debug.LogError("File not found: " + filePath);
            return string.Empty;
        }
    }

    private bool audioReady = false;

    IEnumerator ReadStory()
    {
        while (lineIndex < storyLines.Length)
        {
            // Calculate the complexity of the current line
            var sentenceComplexity = TextComplexity.CalculateComplexity(storyLines[lineIndex]);
            audioReady = false;
            if (sceneComplexity + sentenceComplexity > COMPLEXITY_THRESHOLD)
            {
                // Use the easy read version for higher scene complexity
                tts.GetAudio(storyEasyReadLines[lineIndex]);
            }
            else
            {
                // Use the original story for lower scene complexity
                tts.GetAudio(storyLines[lineIndex]);
            }
            yield return new WaitUntil(() => audioReady);
            yield return new WaitWhile(() => audioSource.isPlaying);
            lineIndex++;
        }
    }
}