using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ContextStudy.Explanations.ScriptableObjects;
using ContextStudy.RecordingSetup.Helpers;
using DefaultNamespace;
using Fidi_Scripts;
using NUnit.Framework;
using UnityEngine;
using Random = UnityEngine.Random;

namespace ContextStudy.Explanations
{
    public class SessionManager : GlobalAccessible<SessionManager>
    {
        public int currentSessionIndex = 0;

        public int currentScenarioIndex = 0;

        public List<int> scenarios;

        public string sessionFolderPath;

        public string userResponsesFolderPath;


        public bool ReplayMode = false;

        public UserModel currentUser;

        public PromptConstraints constraints;
        public CapabilityModel capabilityModel;
        CsvWriter writer;
        public bool GenerateForAllMissing { get; set; }
        public string Language = "DE";

        public Action onAllJobsCompletedForParticipant;
        public bool notTriggeredYet = true;

        string oldParticipantId = "";

        private List<string> fnishedParticiapants = new List<string>();


        public bool StartStudy()
        {
            string userFolder = GameManager.Instance.RecordPath +
                                currentUser.participantId;

            if (fnishedParticiapants.Contains(currentUser.participantId))
            {
                Debug.LogError("Study already completed for participant: " + currentUser.participantId);
                return false;
            }

            fnishedParticiapants.Add(currentUser.participantId);

            if (ReplayMode)
            {
                ExplanationOrchestrator.Instance.getExplanationFromFile = true;
                if (!Directory.Exists(userFolder))
                {
                    Debug.LogError("Cant replay session. User folder not found for participant: " +
                                   currentUser.participantId);
                    Utils.Utils.RunAfterSeconds(2f, Application.Quit);
                }
                else
                {
                    // get the latest session folder by checking the child folder names and getting the one with the highest session index. The naming format is session2_scenario1, so we get the part after "session" and before the underscore to get the session index
                    string[] sessFolders = Directory.GetDirectories(userFolder);
                    int latestSessionIndex = -1;
                    string latestSessionFolder = "";
                    foreach (var sessionFolder in sessFolders)
                    {
                        string sessionFolderName = Path.GetFileName(sessionFolder);
                        string sessionIndexStr =
                            sessionFolderName[
                                (sessionFolderName.LastIndexOf("session") + 7)..sessionFolderName.LastIndexOf("_")];
                        int sessionIndex = int.Parse(sessionIndexStr);
                        if (sessionIndex > latestSessionIndex)
                        {
                            latestSessionIndex = sessionIndex;
                            latestSessionFolder = sessionFolder;
                        }
                    }

                    if (latestSessionIndex == -1)
                    {
                        Debug.LogError(
                            "No session folders found for participant: " + currentUser.participantId);
                        Utils.Utils.RunAfterSeconds(2f, Application.Quit);
                    }
                    else
                    {
                        sessionFolderPath = latestSessionFolder;
                    }
                }
            }
            else
            {
                if (!Directory.Exists(userFolder))
                {
                    //create user folder if it doesn't exist
                    Directory.CreateDirectory(userFolder);
                }

                // check what sessions are already recorded for this user by checking the child folder names
                string[] sessionFolders = Directory.GetDirectories(userFolder);

                List<int> scenariosCopy = new List<int>(scenarios);

                foreach (var sessionFolder in sessionFolders)
                {
                    string sessionFolderName = Path.GetFileName(sessionFolder);

                    string[] names = sessionFolderName.Split("_");

                    string scenarioIndexStr = names[1];

                    int scenarioIndex = int.Parse(scenarioIndexStr.Replace("scenario", ""));

                    scenariosCopy.Remove(scenarioIndex);
                }

                if (scenariosCopy.Count == 0 && scenarios.Count != 0)
                {
                    Debug.LogError("No scenarios left for the user" + currentUser.participantId +
                                   ". All scenarios have been recorded.");
                    return false;
                }

                currentSessionIndex = sessionFolders.Length + 1;

                //string p = sessionFolders;
                // check if the latest session folder contains a file with "ratings" in its name. If not, it means that the previous session is not completed and we should not start a new session    
                bool foundFileWithRatingInaName = false;

                string p = "";
                if (sessionFolders.Length > 0)
                {
                    string latestSessionFolder = sessionFolders.OrderByDescending(f => f).First();

                    List<string> filesInLatestSessionFolder = Directory.GetFiles(latestSessionFolder + "\\ratings").ToList();

                    p = filesInLatestSessionFolder.FirstOrDefault(f =>
                        Path.GetFileName(f).Contains("ratings") && Path.GetExtension(f) == ".csv");
                }


                bool csvExistsForPreviousSession = sessionFolders.Length > 0 && File.Exists(p);

                if (currentSessionIndex > 1 && !csvExistsForPreviousSession)
                {
                    Debug.LogError("Previous session is not completed. ratings.csv file not found for participant " +
                                   currentUser.participantId + " session " + (currentSessionIndex - 1));
                    return false;
                }

                if (currentSessionIndex == 1 || csvExistsForPreviousSession)
                {
                    int randomScenarioIndex = Random.Range(0, scenariosCopy.Count);
                    int selectedScenarioIndex = scenariosCopy[randomScenarioIndex];

                    for (int i = 0; i < transform.childCount; i++)
                    {
                        var child = transform.GetChild(i);
                        child.gameObject.SetActive(i == selectedScenarioIndex);
                    }

                    sessionFolderPath = GameManager.Instance.RecordPath +
                                        currentUser.participantId + "/" +
                                        "session" + currentSessionIndex + "_" +
                                        "scenario" + selectedScenarioIndex;

                    Directory.CreateDirectory(sessionFolderPath);

                    CreateAllExplanationsForParticipant();
                }
            }

            return true;
        }

        public void StartStudyForAll()
        {
            GenerateForAllMissing = true;

            StartCoroutine(StartStudyForAllCoroutine());
        }

        private IEnumerator StartStudyForAllCoroutine()
        {
            // get all subfolders from the user record folder. Each subfolder is a participant ID folder

            List<string> participants = Directory.GetDirectories(GameManager.Instance.RecordPath)
                .Select(Path.GetFileName).ToList();

            bool IsRunningStudyForParticipant = true;

            onAllJobsCompletedForParticipant += () => { IsRunningStudyForParticipant = false; };

            foreach (var participantId in participants)
            {
                if (File.Exists(GameManager.Instance.RecordPath + participantId + "/" + participantId + ".json"))
                {
                    IsRunningStudyForParticipant = true;
                    SetCurrentUserByParticipantId(participantId);
                    if (StartStudy())
                    {
                        ExplanationOrchestrator.Instance.StartUp();
                    }
                    else
                    {
                        Debug.LogError("Failed to start study for participant: " + participantId);
                        IsRunningStudyForParticipant = false;
                    }
                }
                else
                {
                    Debug.LogError("User model file not found for participant: " + participantId);
                    IsRunningStudyForParticipant = false;
                }

                yield return new WaitUntil(() => !IsRunningStudyForParticipant);
                IsRunningStudyForParticipant = true;
            }

            Debug.Log("Finished running study for all participants.");
        }

        public void ExplanationDone((string aux, bool speakbool) data)
        {
            if (notTriggeredYet)
            {
                notTriggeredYet = false;

                if (data.speakbool)
                    Utils.Utils.RunAfterSeconds(1.5f, () => { ExplanationRatingManager.Instance.Show(); });
            }
        }


        private void Start()
        {
            // get all ratings files from the RecordPath and copy them to a new folder called "AllExplanations" in the RecordPath. since they are all called explanations.csv we need to rename them to Pn_Session_explanations.csv where n is the participant ID and session is the session index.
            // The file structure is RecordPath/ParticipantID/SessionFolder/explanations.csv

            // make sure that the "AllExplanations" folder exists

            /*
            if (!Directory.Exists(GameManager.Instance.RecordPath + "AllExplanations"))
            {
                Directory.CreateDirectory(GameManager.Instance.RecordPath + "AllExplanations");
            }

            string destinationFolder2 = GameManager.Instance.RecordPath + "AllExplanations/";


            foreach (var participantsFolder in Directory.GetDirectories(GameManager.Instance.RecordPath))
            {
                string participantId = Path.GetFileName(participantsFolder);

                foreach (var sessionFolder in Directory.GetDirectories(participantsFolder))
                {
                    string sessionFolderName = Path.GetFileName(sessionFolder).Split("_")[0].Replace("ession",""); // get the part before the underscore to get the session index
                    string ratingsFilePath = sessionFolder + "/explanations.csv";

                    if (File.Exists(ratingsFilePath))
                    {
                        Directory.CreateDirectory(destinationFolder2);
                        string destinationFilePath = destinationFolder2 + participantId + "_" + sessionFolderName + "_explanations.csv";
                        File.Copy(ratingsFilePath, destinationFilePath, true);
                    }
                }

            }
            Debug.Log("Finished copying ratings files to AllRatings folder. Quitting application.");
            */

            // combine all ratings files into one fille called "CombinedRatings.csv" in the "AllRatings" folder. The combined file should have the same header as the individual files and all the rows from the individual files. The requestId colum should be removed. The participant id and session index should be extracted from the file name as one string and replace the participantId column with that string. So the participantId column will have values like "P_1_S1", "P_1_S2", etc.    


            // the file name format is P_1_s1_ratings.csv so removing the "_ratings.csv" part gives us the string for the new participantId column value. We also need to remove the "requestId" column from the header and all rows. We can do this by reading all lines from the file, modifying the header and rows, and then writing them to the combined file. We need to do this for all files in the "AllRatings" folder and append them to the "CombinedRatings.csv" file. If the "CombinedRatings.csv" file does not exist, we need to create it and write the header before appending the rows. If it already exists, we just append the rows without writing the header again.

            /*
            if (File.Exists(GameManager.Instance.RecordPath + "AllExplanations/CombinedExplanations.csv"))
            {
                File.Delete(GameManager.Instance.RecordPath + "AllExplanations/CombinedExplanations.csv");
            }

            string combinedFilePath = GameManager.Instance.RecordPath + "AllExplanations/CombinedExplanations.csv";
            bool headerWritten = false;
            foreach (var participantsFile in Directory.GetFiles(GameManager.Instance.RecordPath + "AllExplanations"))
            {
                if (Path.GetExtension(participantsFile) != ".csv")
                {
                    continue;
                }

                if (Path.GetFileName(participantsFile) == "CombinedExplanations.csv")
                {
                    continue;
                }

                string participantIdAndSession =
                    Path.GetFileName(participantsFile)
                        .Replace("_explanations.csv",
                            ""); // get the part before "_ratings.csv" to use as participantId value in the combined file

                string sessionIndexStr =
                    participantIdAndSession.Split("_")[2].Replace("s", ""); // get the session part from the file name
                string participantIdStr =
                    participantIdAndSession.Split("_")[1]; // get the participant part from the file name

                string newPartID = "P_" + participantIdStr;


                List<string> lines = File.ReadAllLines(participantsFile).ToList();

                if (lines.Count == 0)
                {
                    continue;
                }

                if (!headerWritten)
                {
                    // modify header by removing "requestId" column and replacing "participantId" with "participantIdAndSession"
                    string modifiedHeader = lines[0].Replace("incidentId", "participantId,sessionIndex,scenarioSetting_eventCriticality,scenarioSetting_trafficDensity,scenarioSetting_roadType,incidentId");
                    File.WriteAllText(combinedFilePath, modifiedHeader + Environment.NewLine);
                    headerWritten = true;
                }

                List<string> modifiedLines = new List<string>();

                for (int i = 1; i < lines.Count; i++)
                {
                    string line = lines[i];
                    bool write = !(line.Length == 0 || !char.IsDigit(line[0]) || line[0] == '0');
                    // only prepend participant and session index to the line starts with a number from 1 to 8 (incidentId column) to avoid adding participant and session to the lines that are not actual ratings data (e.g., if there are any notes or comments in the file that do not have an incidentId)
                    
                    
                    if (write)
                    {
                        string incidentScenarioSetting = GetScenarioSetting (int.Parse(sessionIndexStr)-1, line.Split(',')[0]); 

                        string modifiedLine = newPartID + "," + sessionIndexStr + "," + incidentScenarioSetting + "," + line ;
                        modifiedLines.Add(modifiedLine);
                    }
                    else
                    {
                        modifiedLines.Add(line);
                    }
                    // prepend participant and sessionIndex to the line.
                }

                File.AppendAllLines(combinedFilePath, modifiedLines);
            }
            
            
            
            
            
            
            
            
            

            Debug.Log("Finished combining ratings files into CombinedRatings.csv. Quitting application.");
            Application.Quit();
            return;*/
            
            //Get All Incidents from all scenarios and print their Description technical detail and their scenario setting in the console for each incident. 
            
            /*
            string allIncidentsInfo = "";
            
            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                List<IncidentTrigger> incidentTriggers = new List<IncidentTrigger>(child.GetComponentsInChildren<IncidentTrigger>());

                foreach (var incidentTrigger in incidentTriggers)
                {
                    allIncidentsInfo += "Incident ID: " + incidentTrigger.incidentId + "\n";
                    allIncidentsInfo += "Incident Description: " + incidentTrigger.description + "\n";
                    allIncidentsInfo += "Incident Technical Detail: " + incidentTrigger.technicalDetails + "\n";
                    allIncidentsInfo += "Scenario Setting: " + incidentTrigger.scenarioSetting.eventCriticality + ", " +
                                        incidentTrigger.scenarioSetting.trafficDensity + ", " +
                                        incidentTrigger.scenarioSetting.roadType + "\n\n";
                }
            }
            Debug.Log(allIncidentsInfo);
return;
*/



            if (ReplayMode)
            {
                ExplanationOrchestrator.Instance.getExplanationFromFile = true;

                OpenAITTSPlayer.Instance.OnPlayEnd += ExplanationDone;
            }

            string userModelFilePath = GameManager.Instance.UserJsonPath;

            // get all files in the user model folder

            List<string> userModelFiles = new List<string>(Directory.GetFiles(userModelFilePath, "*.json"));

            foreach (var path in userModelFiles)
            {
                // get name of the file without extension
                string fileName = Path.GetFileNameWithoutExtension(path);
                string participantId = fileName; // assuming the file name is the participant ID

                if (!File.Exists(GameManager.Instance.RecordPath + participantId + "/" +
                                 participantId + ".json"))
                {
                    // copy file to the explanation responses folder with the same participant ID folder and name
                    string destinationFolder = GameManager.Instance.RecordPath + participantId;
                    Directory.CreateDirectory(destinationFolder);
                    string destinationFilePath = destinationFolder + "/" + participantId + ".json";
                    File.Copy(path, destinationFilePath);
                }
            }
        }

        private string GetScenarioSetting(int sessionIndex, string incidentNumber)
        {
            List<IncidentTrigger> incidentTriggers = new List<IncidentTrigger>();
            // get all incident triggers form the child object that is named "Scenario " + sessionIndex

            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child.name == "Scenario " + sessionIndex)
                {
                    incidentTriggers = new List<IncidentTrigger>(child.GetComponentsInChildren<IncidentTrigger>());
                    break;
                }
            }

            foreach (var incidentTrigger in incidentTriggers.Where(incidentTrigger => incidentTrigger.incidentId == incidentNumber))
            {
                return (int)incidentTrigger.scenarioSetting.eventCriticality + "," +
                       (int)incidentTrigger.scenarioSetting.trafficDensity + "," +
                       (int)incidentTrigger.scenarioSetting.roadType;
            }

            return "-1,-1,-1"; // return this if no matching incident trigger is found
        }


        public void CreateAllExplanationsForParticipant()
        {
            StartCoroutine(RunThroughAllIncidentsForParticipant());
        }

        private IEnumerator RunThroughAllIncidentsForParticipant()
        {
            Debug.Log("Starting to run through all incident triggers for participant: " +
                      Instance.currentUser.participantId);

            string currentSessionFolderPath = sessionFolderPath;
            int sessionIndex = int.Parse(currentSessionFolderPath.Substring(
                currentSessionFolderPath.LastIndexOf("_scenario"),
                currentSessionFolderPath.Length - currentSessionFolderPath.LastIndexOf("_scenario")).Replace(
                "_scenario", ""));
            List<IncidentTrigger> incidentTriggers = new List<IncidentTrigger>();
            // get all incident triggers form the child object that is named "Scenario " + sessionIndex

            for (int i = 0; i < transform.childCount; i++)
            {
                var child = transform.GetChild(i);
                if (child.name == "Scenario " + sessionIndex)
                {
                    incidentTriggers = new List<IncidentTrigger>(child.GetComponentsInChildren<IncidentTrigger>());
                    break;
                }
            }

            if (incidentTriggers.Count == 0)
            {
                Debug.LogError("No incident triggers found for session index: " + sessionIndex);
                yield break;
            }

            // sort the incident triggers by their incident triggerid 
            bool IsDoneGeneratingAudio = false;
            OpenAITTSPlayer.Instance.OnDoneGeneratingAudio += () => { IsDoneGeneratingAudio = true; };

            incidentTriggers.Sort((a, b) => a.incidentId.CompareTo(b.incidentId));

            foreach (var incidentTrigger in incidentTriggers)
            {
                incidentTrigger.OnEntryTrigger();

                yield return new WaitUntil(() => IsDoneGeneratingAudio);
                Debug.Log("Finished generating audio for incident: " + incidentTrigger.incidentId);
                IsDoneGeneratingAudio = false;
            }

            OpenAITTSPlayer.Instance.OnDoneGeneratingAudio = null;

            Debug.Log("Finished running through all incident triggers for participant: " +
                      Instance.currentUser.participantId);


            onAllJobsCompletedForParticipant?.Invoke();
        }

        public void OnIncidentTriggered(ExplanationRequest explanationRequest)
        {
            ExplanationOrchestrator.Instance.OnIncidentTriggered(explanationRequest);
        }

        public bool SetCurrentUserByParticipantId(string participantId)
        {
            // get user model file from the session folder
            string userModelFilePath = GameManager.Instance.RecordPath + participantId + "/" +
                                       participantId + ".json";

            if (!File.Exists(userModelFilePath))
            {
                return false;
            }

            string userModelJson = File.ReadAllText(userModelFilePath);

            currentUser = UserModel.FromJson(userModelJson);

            return true;
        }

        public void OnDestroy()
        {
            // flush and dispose any writers if needed
            writer?.Flush();
            writer?.Dispose();
        }

        public void SaveExplanationRating(ExplanationRating currentRating)
        {
            string ratingsFilePath = sessionFolderPath + "/ratings/" + StudyStartupUi.Instance.participantIdInput.text + "ratings.csv";

            if (!File.Exists(ratingsFilePath))
            {
                writer = new CsvWriter(ratingsFilePath);
                writer.WriteRow(new List<string>
                {
                    "unixTimeUtc",
                    "participantId",
                    "sessionIndex",
                    "incidentId",
                    "requestId",
                    "levelOfDetail",
                    "levelOfEmpathy",
                    "frequencyOfUse",
                    "scenarioSetting_eventCriticality",
                    "scenarioSetting_trafficDensity",
                    "scenarioSetting_roadType",
                    "IncidentDescription"
                });
            }
            else if (writer == null)
            {
                writer = new CsvWriter(ratingsFilePath, append: true);
            }

            writer.WriteRow(new List<string>
            {
                currentRating.unixTimeUtc.ToString(),
                currentRating.participantId,
                currentRating.sessionIndex.ToString(),
                currentRating.incidentId,
                currentRating.requestId,
                currentRating.levelOfDetail,
                currentRating.levelOfEmpathy,
                currentRating.frequencyOfUse,
                ExplanationOrchestrator.Instance.currentExplanationRequest.scenarioSetting.eventCriticality
                    .ToString(),
                ExplanationOrchestrator.Instance.currentExplanationRequest.scenarioSetting.trafficDensity
                    .ToString(),
                ExplanationOrchestrator.Instance.currentExplanationRequest.scenarioSetting.roadType.ToString(),
                ExplanationOrchestrator.Instance.currentExplanationRequest.incident.description
            });
        }
    }
}