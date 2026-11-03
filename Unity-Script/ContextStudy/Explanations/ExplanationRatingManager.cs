using System;
using System.Collections;
using TMPro;
using UnityEngine;
using Button = UnityEngine.UI.Button;
using Toggle = UnityEngine.UI.Toggle;

namespace ContextStudy.Explanations
{
    public class ExplanationRatingManager : UiPanel<ExplanationRatingManager>
    {
        [SerializeField] private ExplanationRating currentRating;

        [SerializeField] private Toggle FrequencyGoodToggle;
        [SerializeField] private Toggle FrequencyLessInAScenarioLikeThisToggle;
        [SerializeField] private Toggle FrequencyNeverInAScenarioLikeThisToggle;

        [SerializeField] private Toggle wantedMoreDetailToggle;
        [SerializeField] private Toggle wantedSameDetailToggle;
        [SerializeField] private Toggle wantedLessDetailToggle;

        [SerializeField] private Toggle wantedMoreEmpathyToggle;
        [SerializeField] private Toggle wantedSameEmpathyToggle;
        [SerializeField] private Toggle wantedLessEmpathyToggle;

        [SerializeField] private Button submitButton;


        [SerializeField] private TextMeshProUGUI warningText;
        Coroutine warnIncompleteRatingCoroutine;

        Color originalWarningTextColor;

        private new void Start()
        {
            base.Start();
            ResetRating();
            originalWarningTextColor = warningText.color;
            //gameObject.SetActive(false); // hide the rating UI until needed
            RecursivelyGoThroughAllChildrenAndSetLayerToUi(transform.parent);
        }

        public override void Show()
        {
            base.Show();

            currentRating.participantId = SessionManager.Instance.currentUser.participantId;
            currentRating.sessionIndex = SessionManager.Instance.currentSessionIndex;
            currentRating.incidentId = ExplanationOrchestrator.Instance.currentIncidentId;
            currentRating.requestId = ExplanationOrchestrator.Instance.currentExplanationRequestId.ToString();
            // Reset the rating each time the UI is shown

            PauseGame();
        }

        private void RecursivelyGoThroughAllChildrenAndSetLayerToUi(Transform parent)
        {
            foreach (Transform child in parent)
            {
                child.gameObject.layer = LayerMask.NameToLayer("UI");
                RecursivelyGoThroughAllChildrenAndSetLayerToUi(child);
            }
        }


        protected override void AddListeners()
        {
            submitButton.onClick.AddListener(SubmitRating);


            FrequencyGoodToggle.onValueChanged.AddListener(OnFrequencyGoodToggleChanged);
            FrequencyLessInAScenarioLikeThisToggle.onValueChanged.AddListener(
                OnFrequencyLessInAScenarioLikeThisToggleChanged);
            FrequencyNeverInAScenarioLikeThisToggle.onValueChanged.AddListener(
                OnFrequencyNeverInAScenarioLikeThisToggleChanged);

            wantedLessDetailToggle.onValueChanged.AddListener(OnWantedLessDetailToggle);
            wantedSameDetailToggle.onValueChanged.AddListener(OnWantedSameDetailToggle);
            wantedMoreDetailToggle.onValueChanged.AddListener(OnWantedMoreDetailToggle);
            wantedLessEmpathyToggle.onValueChanged.AddListener(OnWantedLessEmpathyToggle);
            wantedSameEmpathyToggle.onValueChanged.AddListener(OnWantedSameEmpathyToggle);
            wantedMoreEmpathyToggle.onValueChanged.AddListener(OnWantedMoreEmpathyToggle);


            /*
            claritySlider.onValueChanged.AddListener(value => currentRating.clarity = (int)value);
            usefulnessSlider.onValueChanged.AddListener(value => currentRating.usefulness = (int)value);
            detailSatisfactionSlider.onValueChanged.AddListener(value => currentRating.detailSatisfaction = (int)value);
            wantedMoreDetailToggle.onValueChanged.AddListener(OnWantedMoreDetailToggleChanged);
            wantedLessDetailToggle.onValueChanged.AddListener(OnWantedLessDetailToggleChanged);

            wantedMoreTechnicalToggle.onValueChanged.AddListener(OnWantedTechnicalDetailToggleChanged);
            wantedLessTechnicalToggle.onValueChanged.AddListener(OnWantedLessTechnicalDetailToggleChanged);

            wantedMoreEmpathyToggle.onValueChanged.AddListener(OnWantedMoreEmpathyToggleChanged);
            wantedLessEmpathyToggle.onValueChanged.AddListener(OnWantedLessEmpathyToggleChanged);*/


            //  preferredTypeDropdown.onValueChanged.AddListener(index => currentRating.preferredType = (CoreDataStructures.ExplanationType)index);
            //  freeTextField.onValueChanged.AddListener(text => currentRating.freeText = text);
        }


        private void OnFrequencyGoodToggleChanged(bool isOn)
        {
            if (isOn)
            {
                currentRating.frequencyOfUse = "keep as is in scenario like this";
                FrequencyLessInAScenarioLikeThisToggle.isOn = false;
                FrequencyNeverInAScenarioLikeThisToggle.isOn = false;
            }
        }

        private void OnFrequencyLessInAScenarioLikeThisToggleChanged(bool isOn)
        {
            if (isOn)
            {
                currentRating.frequencyOfUse = "less in a scenario like this";
                FrequencyGoodToggle.isOn = false;
                FrequencyNeverInAScenarioLikeThisToggle.isOn = false;
            }
        }

        private void OnFrequencyNeverInAScenarioLikeThisToggleChanged(bool isOn)
        {
            if (isOn)
            {
                currentRating.frequencyOfUse = "never in a scenario like this";
                FrequencyGoodToggle.isOn = false;
                FrequencyLessInAScenarioLikeThisToggle.isOn = false;
            }
        }

        private void OnWantedMoreDetailToggle(bool isOn)
        {
            if (isOn)
            {
                currentRating.levelOfDetail = "more";
                wantedSameDetailToggle.isOn = false;
                wantedLessDetailToggle.isOn = false;
            }
        }

        private void OnWantedSameDetailToggle(bool isOn)
        {
            if (isOn)
            {
                currentRating.levelOfDetail = "keep";
                wantedMoreDetailToggle.isOn = false;
                wantedLessDetailToggle.isOn = false;
            }
        }

        private void OnWantedLessDetailToggle(bool isOn)
        {
            if (isOn)
            {
                currentRating.levelOfDetail = "less";
                wantedMoreDetailToggle.isOn = false;
                wantedSameDetailToggle.isOn = false;
            }
        }

        private void OnWantedMoreEmpathyToggle(bool isOn)
        {
            if (isOn)
            {
                currentRating.levelOfEmpathy = "more";
                wantedSameEmpathyToggle.isOn = false;
                wantedLessEmpathyToggle.isOn = false;
            }
        }

        private void OnWantedSameEmpathyToggle(bool isOn)
        {
            if (isOn)
            {
                currentRating.levelOfEmpathy = "keep";
                wantedMoreEmpathyToggle.isOn = false;
                wantedLessEmpathyToggle.isOn = false;
            }
        }

        private void OnWantedLessEmpathyToggle(bool isOn)
        {
            if (isOn)
            {
                currentRating.levelOfEmpathy = "less";
                wantedMoreEmpathyToggle.isOn = false;
                wantedSameEmpathyToggle.isOn = false;
            }
        }


        /*
        private void OnWantedMoreDetailToggleChanged(bool isOn)
        {
            currentRating.wantedMoreDetail = isOn;
            if (isOn)
            {
                // If they want more detail, they probably don't want less technicality
                wantedLessDetailToggle.isOn = false;
                currentRating.wantedLessDetail = false;
            }
        }

        private void OnWantedLessDetailToggleChanged(bool isOn)
        {
            currentRating.wantedLessDetail = isOn;
            if (isOn)
            {
                // If they want less detail, they probably don't want more technicality
                wantedMoreDetailToggle.isOn = false;
                currentRating.wantedMoreDetail = false;
            }
        }

        private void OnWantedTechnicalDetailToggleChanged(bool isOn)
        {
            currentRating.wantedMoreTechnical = isOn;
            if (isOn)
            {
                // If they want more technical detail, they probably don't want less technical detail
                wantedLessTechnicalToggle.isOn = false;
                currentRating.wantedLessTechnical = false;
            }
        }

        private void OnWantedLessTechnicalDetailToggleChanged(bool isOn)
        {
            currentRating.wantedLessTechnical = isOn;
            if (isOn)
            {
                // If they want less technical detail, they probably don't want more technical detail
                wantedMoreTechnicalToggle.isOn = false;
                currentRating.wantedMoreTechnical = false;
            }
        }

        private void OnWantedMoreEmpathyToggleChanged(bool isOn)
        {
            currentRating.wantedMoreEmpathy = isOn;
            if (isOn)
            {
                // If they want more empathy, they probably don't want less empathy
                wantedLessEmpathyToggle.isOn = false;
                currentRating.wantedLessEmpathy = false;
            }
        }

        private void OnWantedLessEmpathyToggleChanged(bool isOn)
        {
            currentRating.wantedLessEmpathy = isOn;
            if (isOn)
            {
                // If they want less empathy, they probably don't want more empathy
                wantedMoreEmpathyToggle.isOn = false;
                currentRating.wantedMoreEmpathy = false;
            }
        }
        */


        protected override void RemoveListeners()
        {
            submitButton.onClick.RemoveListener(SubmitRating);
            FrequencyGoodToggle.onValueChanged.RemoveListener(OnFrequencyGoodToggleChanged);
            FrequencyLessInAScenarioLikeThisToggle.onValueChanged.RemoveListener(
                OnFrequencyLessInAScenarioLikeThisToggleChanged);
            FrequencyNeverInAScenarioLikeThisToggle.onValueChanged.RemoveListener(
                OnFrequencyNeverInAScenarioLikeThisToggleChanged);

            wantedLessDetailToggle.onValueChanged.RemoveListener(OnWantedLessDetailToggle);
            wantedSameDetailToggle.onValueChanged.RemoveListener(OnWantedSameDetailToggle);
            wantedMoreDetailToggle.onValueChanged.RemoveListener(OnWantedMoreDetailToggle);
            wantedLessEmpathyToggle.onValueChanged.RemoveListener(OnWantedLessEmpathyToggle);
            wantedSameEmpathyToggle.onValueChanged.RemoveListener(OnWantedSameEmpathyToggle);
            wantedMoreEmpathyToggle.onValueChanged.RemoveListener(OnWantedMoreEmpathyToggle);


            /*
            claritySlider.onValueChanged.RemoveAllListeners();
            usefulnessSlider.onValueChanged.RemoveAllListeners();
            detailSatisfactionSlider.onValueChanged.RemoveAllListeners();
            wantedMoreDetailToggle.onValueChanged.RemoveAllListeners();
            wantedLessTechnicalToggle.onValueChanged.RemoveAllListeners();
            wantedMoreEmpathyToggle.onValueChanged.RemoveAllListeners();*/
            //  preferredTypeDropdown.onValueChanged.RemoveAllListeners();
            //  freeTextField.onValueChanged.RemoveAllListeners();
        }


        public void Initialize(string participantId, int sessionIndex, string incidentId, string requestId)
        {
            currentRating.participantId = participantId;
            currentRating.sessionIndex = sessionIndex;
            currentRating.incidentId = incidentId;
            currentRating.requestId = requestId;

            ResetRating();
        }

        public void ShowWithWarning(string warningMessage)
        {
            warningText.text = warningMessage;
            if (warnIncompleteRatingCoroutine != null)
            {
                StopCoroutine(warnIncompleteRatingCoroutine);
            }

            warnIncompleteRatingCoroutine = StartCoroutine(ShowWarningTemporarily());
        }

        private IEnumerator ShowWarningTemporarily()
        {
            warningText.gameObject.SetActive(true);
            yield return new WaitForSeconds(3f);
            //fade out the warning text over 1 second
            float fadeDuration = 1f;
            float elapsedTime = 0f;
            while (elapsedTime < fadeDuration)
            {
                elapsedTime += Time.deltaTime;
                float alpha = Mathf.Lerp(1f, 0f, elapsedTime / fadeDuration);
                warningText.color = new Color(originalWarningTextColor.r, originalWarningTextColor.g,
                    originalWarningTextColor.b, alpha);
                yield return null;
            }

            warningText.color = originalWarningTextColor;
            warningText.gameObject.SetActive(false);
        }

        private void SubmitRating()
        {
            if (!FrequencyGoodToggle.isOn &&
                !FrequencyLessInAScenarioLikeThisToggle.isOn &&
                !FrequencyNeverInAScenarioLikeThisToggle.isOn &&
                !wantedLessDetailToggle.isOn && !wantedSameDetailToggle.isOn && !wantedMoreDetailToggle.isOn &&
                !wantedLessEmpathyToggle.isOn && !wantedSameEmpathyToggle.isOn && !wantedMoreEmpathyToggle.isOn)
            {
                ShowWithWarning("Please complete the rating before submitting!");
                return;
            }

            if (!wantedLessDetailToggle.isOn && !wantedSameDetailToggle.isOn && !wantedMoreDetailToggle.isOn)
            {
                ShowWithWarning("Please select your preference for level of detail!");
                return;
            }

            if (!wantedLessEmpathyToggle.isOn && !wantedSameEmpathyToggle.isOn && !wantedMoreEmpathyToggle.isOn)
            {
                ShowWithWarning("Please select your preference for level of empathy!");
                return;
            }

            if (!FrequencyGoodToggle.isOn && !FrequencyLessInAScenarioLikeThisToggle.isOn &&
                !FrequencyNeverInAScenarioLikeThisToggle.isOn)
            {
                ShowWithWarning("Please select a frequency of use!");
                return;
            }

            currentRating.unixTimeUtc = DateTimeOffset.UtcNow.ToUnixTimeSeconds();

            SessionManager.Instance.SaveExplanationRating(currentRating);

            ResetRating();

            Hide();

            if (ExplanationOrchestrator.Instance.currentIncidentId == "4")
            {
                // If this is the last incident, show the end frame
                EndFrame.Instance.SetAndShow(StudyStartupUi.Instance.participantIdInput.text);
            }
            else
            {
                ResumeGame();
            }
        }

        public void PauseGame()
        {
            Time.timeScale = 0f;
        }

        public void ResumeGame()
        {
            Time.timeScale = 1f;
        }


        private void ResetRating()
        {
            currentRating = new ExplanationRating();

            wantedLessDetailToggle.isOn = false;
            wantedSameDetailToggle.isOn = false;
            wantedMoreDetailToggle.isOn = false;
            wantedLessEmpathyToggle.isOn = false;
            wantedSameEmpathyToggle.isOn = false;
            wantedMoreEmpathyToggle.isOn = false;


            FrequencyGoodToggle.isOn = false;
            FrequencyLessInAScenarioLikeThisToggle.isOn = false;
            FrequencyNeverInAScenarioLikeThisToggle.isOn = false;

            warningText.gameObject.SetActive(false);
            warningText.text = "";

            /*claritySlider.value = 1;
            usefulnessSlider.value = 1;
            detailSatisfactionSlider.value = 1;
            wantedMoreDetailToggle.isOn = false;
            wantedLessDetailToggle.isOn = false;
            wantedMoreTechnicalToggle.isOn = false;
            wantedLessTechnicalToggle.isOn = false;
            wantedMoreEmpathyToggle.isOn = false;
            wantedLessEmpathyToggle.isOn = false;*/
            //preferredTypeDropdown.value = 0;
            //freeTextField.text = "";
        }
    }
}