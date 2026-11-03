using System;
using System.Collections.Generic;
using System.IO;
using ContextStudy.Explanations.ScriptableObjects;
using ContextStudy.RecordingSetup.Helpers;
using DefaultNamespace;
using Fidi_Scripts;
using UnityEngine;

namespace ContextStudy.Explanations
{
    public class ExplanationOrchestrator : GlobalAccessible<ExplanationOrchestrator>
    {
        [SerializeField] public bool getExplanationFromFile = true;

        [SerializeField] private UserModelUpdater updater;

        [SerializeField] private String userPrompt;

        protected CsvWriter Writer;

        private List<string> Columns = new()
        {
            "participantId", "sessionIndex", "scenarioSetting_eventCriticality", "scenarioSetting_trafficDensity",
            "scenarioSetting_roadType", "incidentId", "userPrompt", "input", "instruction", "type", "responseAudioPath",
            "reasoning"
        };

        private List<List<string>> Rows = new();

        public string currentIncidentId;

        public ExplanationRequest currentExplanationRequest;

        public Guid currentExplanationRequestId;

        public bool HasBeenStartedUp;

        public void StartUp()
        {
            if (getExplanationFromFile)
            {
                string path = Path.Combine(SessionManager.Instance.sessionFolderPath, "explanations" + SessionManager.Instance.Language + ".csv");
                if (File.Exists(path))
                {
                    List<string[]> csvRows = CsvIO.ReadRows(path, ",");
                    Rows = csvRows.ConvertAll(row => new List<string>(row));
                    Debug.Log("Read " + csvRows.Count + " rows from explanations.csv");
                }
            }
            else
            {
                SetupWriterIfNeeded();
            }
        }


        public void OnIncidentTriggered(ExplanationRequest explanationRequest)
        {
            currentExplanationRequest = explanationRequest;
            currentIncidentId = explanationRequest.incident.incidentId;
            UserModelHistory history = new UserModelHistory
            {
                sessions = UserModelHistory.GetSessionsFromCsv(
                    GameManager.Instance.RecordPath + explanationRequest.user.participantId,
                    SessionManager.Instance.currentSessionIndex)
            };

            currentExplanationRequest.user.history = history;

            if (getExplanationFromFile)
            {
                // get line of rows with incident id equal to currentIncidentId
                List<string> row = Rows.Find(r => r[0] == currentIncidentId);

                string input = row[2];
                string instruction = row[3];
                string type = row[4];
                string filePath = SessionManager.Instance.sessionFolderPath + "\\" + row[5];

                if (type != "Audio")
                {
                    var stringToType =
                        "Due to previous explanation ratings and feedback, there was no explanation generated for this incident.";
                    OpenAITTSPlayer.Instance.Speakbool = false;

                    InfoScreenController.Instance.StartTyping((stringToType, -0f));
                }

                StartCoroutine(
                    OpenAITTSPlayer.Instance.SpeakFromFile(filePath, bool.Parse(type), input)
                );
            }
            else
            {
                userPrompt = PromptBuilder.BuildUserPrompt(BuildRequest(currentExplanationRequest));
                currentExplanationRequestId = GetExplanation(userPrompt); // Get explanation from LLM or textFile
            }
        }

        protected void SetupWriterIfNeeded()
        {
            if (Writer != null) return;

            string path = Path.Combine(SessionManager.Instance.sessionFolderPath, "explanations.csv");
            Writer = new CsvWriter(path);

            if (Columns is { Count: > 0 })
            {
                Writer.WriteRow(Columns);
            }
        }

        public Guid GetExplanation(string prompt)
        {
            Guid jobId = Guid.NewGuid();


            OpenAiConnection.Instance.AddJob(
                prompt, jobId);

            return jobId;
        }

        public class ResultData
        {
            public string input;
            public string instructions;
            public string type;
            public string reasoning;
        }

        public void OnExplanationReceived((Guid id, string result) job)
        {
            ResultData json = JsonUtility.FromJson<ResultData>(job.result);

            string filePath = Path.Combine(SessionManager.Instance.sessionFolderPath, currentIncidentId + ".mp3");

            OpenAITTSPlayer.Instance.Speak(json.input, json.instructions,
                filePath, (json.type == "Audio" && SessionManager.Instance.ReplayMode));

            if (json.type != "Audio")
            {
                var stringToType =
                    "Due to previous explanation ratings and feedback, there was no explanation generated for this incident.";

                InfoScreenController.Instance.StartTyping((stringToType, -0f));
            }

            Writer.WriteRow(SessionManager.Instance.currentUser.participantId,
                SessionManager.Instance.currentSessionIndex.ToString(),
                ((int)currentExplanationRequest.scenarioSetting.eventCriticality).ToString(),
                ((int)currentExplanationRequest.scenarioSetting.trafficDensity).ToString(),
                ((int)currentExplanationRequest.scenarioSetting.roadType).ToString()
                , currentIncidentId, userPrompt,
                json.input, json.instructions, (json.type == "Audio").ToString(),
                currentIncidentId + ".mp3", json.reasoning);
            Writer.Flush();
        }

        protected void OnDestroy()
        {
            Writer?.Dispose();
            Writer = null;
        }

        private void OnEnable()
        {
            OpenAiConnection.Instance.OnJobDone += OnExplanationReceived;
        }

        private ExplanationRequestData BuildRequest(UserModel user, ScenarioSetting scenarioSetting,
            IncidentEvent incident)
        {
            return new ExplanationRequestData
            {
                participantId = user.participantId,
                sessionIndex = user.sessionIndex,
                incidentId = incident.incidentId,
                user = user,
                scenarioSetting = scenarioSetting,
                incident = incident,
                constraints = ConstraintPolicy.From(user, scenarioSetting),
            };
        }

        public ExplanationRequestData BuildRequest(ExplanationRequest explanationRequest)
        {
            return new ExplanationRequestData
            {
                participantId = explanationRequest.user.participantId,
                sessionIndex = explanationRequest.user.sessionIndex,
                incidentId = explanationRequest.incident.incidentId,
                user = explanationRequest.user,
                technicalDetails = explanationRequest.technicalDetails,
                scenarioSetting = explanationRequest.scenarioSetting,
                incident = explanationRequest.incident,
                constraints = explanationRequest.constraints,
                //capabilityModel = explanationRequest.capabilityModel,
                //allowedTypes = explanationRequest.allowedTypes
            };
        }

        private static UserModel Clone(UserModel u) =>
            JsonUtility.FromJson<UserModel>(JsonUtility.ToJson(u));
    }
}