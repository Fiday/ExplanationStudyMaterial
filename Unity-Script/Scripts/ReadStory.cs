using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.Networking;
using Newtonsoft.Json;

namespace Scripts
{
    public class ReadStory : MonoBehaviour
    {
        public StoryData storyData;


        public const float COMPLEXITY_THRESHOLD = 0.5f;

        [Range(0, 1)] public float sceneComplexity = 0f;

        string story, story_easy_read;


        void Start()
        {
            return;
            // Parse the text files into arrays of lines
            story = ReadFile(Application.streamingAssetsPath + "/assets/frankenstein.txt");
            story_easy_read = ReadFile(Application.streamingAssetsPath + "/assets/frankenstein_easy_read.txt");

            string[] storyLines = story.Split('\n', '\r');
            string[] storyEasyReadLines = story_easy_read.Split('\n', '\r');

            if (storyLines.Length != storyEasyReadLines.Length)
            {
                Debug.LogWarning("The number of lines in the story and easy read version do not match.");
            }

            storyData = new StoryData();

            float totalComplexity = 0f;
            for (int i = 0; i < storyLines.Length; i++)
            {
                string original = storyLines[i];
                string easy_read = storyEasyReadLines[i];

                StoryLine line = new StoryLine(original, easy_read);
                float complexity = TextComplexity.CalculateComplexity(original);
                line.complexity = complexity;

                totalComplexity += complexity;

                // Create audi CLip from Local File Path

                string audioFilePath = Application.streamingAssetsPath + $"/AudioData/output_wav/line_{i + 1}.wav";
                string easyReadAudioFilePath =
                    Application.streamingAssetsPath + $"/AudioData/output_easy_wav/line_easy_{i + 1}.wav";

                if (File.Exists(audioFilePath))
                {
                    StartCoroutine(GetAudioClip("file:///" + audioFilePath, i));
                } 

                if (File.Exists(easyReadAudioFilePath))
                {
                    StartCoroutine(GetAudioClip("file:///" + easyReadAudioFilePath, i, true));
                }
                
                if (line.original.Trim() == "")
                {
                    line.audioClip = null;
                    line.easyReadAudioClip = null;
                    line.ready = true;
                }
                
                storyData.lines.Add(line);
            }

            sceneComplexity = totalComplexity / storyData.lines.Count;

            Debug.Log($"Loaded {storyData.lines.Count} lines.");
            
            storyData.parent = this;
            storyData.audioSource = gameObject.AddComponent<AudioSource>();

            //string test = storyData.SerializeToJson();

            StartCoroutine(storyData.PlayStory());
        }

        IEnumerator GetAudioClip(string url, int index, bool isEasyRead = false)
        {
            using UnityWebRequest www = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.WAV);
            yield return www.SendWebRequest();

            if (www.result == UnityWebRequest.Result.ConnectionError)
            {
                Debug.Log(www.error);
            }
            else
            {
                AudioClip myClip = DownloadHandlerAudioClip.GetContent(www);
                if (isEasyRead)
                {
                    storyData.lines[index].easyReadAudioClip = myClip;
                }
                else
                {
                    storyData.lines[index].audioClip = myClip;
                }
                storyData.lines[index].ready = true;
            }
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


        [Serializable]
        public class StoryData
        {
            public List<StoryLine> lines = new List<StoryLine>();
            public int currentLineIndex = 0;
            public float WaitingTimeBetweenLines = 1.0f;
            public AudioSource audioSource;
            public ReadStory parent;
            
            public string SerializeToJson()
            {
                
                
                
                return JsonConvert.SerializeObject(this, Formatting.Indented);
            }

            public StoryLine currentLine;

            public StoryLine GetCurrentLine()
            {
                if (currentLineIndex >= 0 && currentLineIndex < lines.Count)
                {
                    currentLine = lines[currentLineIndex];
                    return lines[currentLineIndex];
                }

                return null;
            }

            public IEnumerator PlayStory()
            {
                yield return new WaitWhile(() => lines.Any(line => !line.ready));
                Debug.Log("Audio clips are ready. Starting playback.");
                while (true)
                {
                    var line = GetCurrentLine();

                    if (!line.audioClip)
                    {
                        yield return new WaitForSeconds(WaitingTimeBetweenLines);
                    }
                    else
                    {
                        if (COMPLEXITY_THRESHOLD > 0 && parent.sceneComplexity > COMPLEXITY_THRESHOLD)
                        {
                            // Play easy read version
                            audioSource.resource = line.easyReadAudioClip;
                        }
                        else
                        {
                            // Play original version
                            audioSource.resource = line.audioClip;
                        }

                        audioSource.Play();

                        if (line.isPlaying)
                        {
                            if (!audioSource.isPlaying)
                            {
                                line.isPlaying = false;
                            }
                        }


                        yield return new WaitUntil(() => !audioSource.isPlaying);
                    }

                    MoveToNextLine();


                    yield return new WaitForSeconds(0.5f);
                }
            }

            public void MoveToNextLine()
            {
                if (currentLineIndex < lines.Count - 1)
                {
                    currentLineIndex++;
                    currentLine = lines[currentLineIndex];
                }
                else
                {
                    currentLine = null;
                }
            }
        }

        [Serializable]
        public class StoryLine
        {
            public string original;
            public string easy_read;
            public float complexity;
            public TextError Error;
            public string audioFilePath;
            public AudioClip audioClip;
            
            
            public AudioClip easyReadAudioClip;
            public bool isPlaying;
            public bool ready;

            public StoryLine(string original, string easy_read)
            {
                this.original = original;
                this.easy_read = easy_read;
                this.complexity = TextComplexity.CalculateComplexity(original);
                // create audio clip from mp3 path
                this.audioClip = null;
                this.Error = null;
                this.easyReadAudioClip = null;
                this.isPlaying = false;
            }
        }
    }
    
    [Serializable]
    public class TextError
    {
        public string message;
        public string type;
        public int position;

        public TextError(string message,string type, int position)
        {
            this.message = message;
            this.type = type;
            this.position = position;
        }
        
    }
}