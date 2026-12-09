using System;
using System.Collections;
using DefaultNamespace;
using TMPro;
using UnityEngine;

namespace ContextStudy.Explanations
{
    public class InfoScreenController : GlobalAccessible<InfoScreenController>
    {
        [SerializeField] private TextMeshProUGUI InfoScreenText;

        [SerializeField] private float charsPerSecond = 20f;
        private string fullText;
        private float timer;
        private int currentCharIndex;
        private bool isTyping;

        private float timeToMakeTextdisappearAfterDoneTYping = 4f;

        Coroutine typingCoroutine;
        
        public Action<string> OnTextDoneAppeared;


        public void SetInfoText(string text)
        {
            InfoScreenText.text = text;
        }

        private void Start()
        {
            OpenAITTSPlayer.Instance.OnPlayStart += StartTyping;
        }

        public void StartTyping((string text, float audioClipLength) data)
        {
            fullText = data.text;
            InfoScreenText.enableAutoSizing = true;
            timer = 0f;
            currentCharIndex = 0;
            isTyping = true;

            if (typingCoroutine != null)
            {
                StopCoroutine(typingCoroutine);
            }

            typingCoroutine = StartCoroutine(TypeText(data.audioClipLength));
        }


        // Set the text immediately without typing effect but hide the text that is not yet typed out
        private IEnumerator TypeText(float audioClipLength = 0f)
        {
            // If audioClipLength is provided, calculate the charsPerSecond based on the length of the text and the audio clip length
            if (audioClipLength > 0f)
            {
                charsPerSecond = fullText.Length / audioClipLength;
            }

            while (isTyping)
            {
                timer += Time.deltaTime;
                int charsToShow = Mathf.FloorToInt(timer * charsPerSecond);
                if (charsToShow > currentCharIndex)
                {
                    currentCharIndex = charsToShow;
                    int safeIndex = Mathf.Clamp(currentCharIndex, 0, fullText.Length);

                    if (safeIndex >= fullText.Length)
                    {
                        InfoScreenText.text = fullText;
                        isTyping = false;
                    }
                    else
                    {
                        string visible = fullText.Substring(0, safeIndex);
                        string hidden = fullText.Substring(safeIndex); // safeIndex < fullText.Length here
                        InfoScreenText.text = visible + "<color=#00000000>" + hidden + "</color>";
                    }
                }

                yield return null;
            }

            InfoScreenText.text = fullText;
            
            OnTextDoneAppeared?.Invoke(fullText);

            yield return new WaitForSeconds(timeToMakeTextdisappearAfterDoneTYping);
            
            InfoScreenText.text = "";
        }
    }
}