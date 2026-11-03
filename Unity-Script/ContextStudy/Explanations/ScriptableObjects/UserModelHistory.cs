using System.Collections.Generic;
using ContextStudy.RecordingSetup.Helpers;
using UnityEngine;

namespace ContextStudy.Explanations.ScriptableObjects
{
    [System.Serializable]
    public class UserModelHistory
    {
        public List<SessionSummary> sessions = new();

        public override string ToString()
        {
            if (sessions.Count == 0)
                return "No previous sessions.";
            
            string result = "Previous Sessions Feedback:";
            foreach (var session in sessions)
            {
                result += "\n" + session;
            }

            return result;
        }

        public static List<SessionSummary> GetSessionsFromCsv(string participantFolderPath, int currentSessionIndex = -1)
        {
            List<SessionSummary> sessionSummaries = new List<SessionSummary>();
            // Get all subfolders that have the word "Session" in them. This is the naming format : session2_scenario1 
            string[] sessionFolders = System.IO.Directory.GetDirectories(participantFolderPath, "*session*");

            foreach (var sessionFolder in sessionFolders)
            {
                
                string scenarioId = sessionFolder[(sessionFolder.LastIndexOf("_") + 1)..].Replace("scenario", ""); // get the scenario id from the folder name. The naming format is session2_scenario1, so we get the part after the underscore and remove the word "scenario"
                string sessionIndexStr =
                    sessionFolder[(sessionFolder.LastIndexOf("session") + 7)..sessionFolder.LastIndexOf("_")];
                
                if (int.Parse(sessionIndexStr) >= currentSessionIndex) // only include sessions that are before the current session index
                    continue;

                string ratingsFilePath = System.IO.Path.Combine(sessionFolder, "ratings.csv");
                if (System.IO.File.Exists(ratingsFilePath))
                {
                    SessionSummary sessionSummary = new SessionSummary();
                    sessionSummary.sessionIndex = int.Parse(sessionIndexStr);
                    sessionSummary.scenarioId = scenarioId;

                    // read the ratings.csv file and populate the incidentFeedbacks list in sessionSummary
                    string[] lines = System.IO.File.ReadAllLines(ratingsFilePath);
                    for (int i = 1; i < lines.Length; i++) // start from 1 to skip header
                    {
                        string[] cells = CsvIO.SplitLine(lines[i],','); // split the line into cells using comma as separator
                        SessionSummary.IncidentFeedback feedback = new SessionSummary.IncidentFeedback
                        {
                            incidentId = cells[3],
                            IncidentDescription = cells[11],
                            scenarioSetting = ScriptableObject.CreateInstance<ScenarioSetting>()
                        };

                        feedback.scenarioSetting.eventCriticality =
                            (CoreDataStructures.EventCriticality)System.Enum.Parse(
                                typeof(CoreDataStructures.EventCriticality), cells[8]);
                        feedback.scenarioSetting.trafficDensity =
                            (CoreDataStructures.TrafficDensity)System.Enum.Parse(
                                typeof(CoreDataStructures.TrafficDensity), cells[9]);
                        feedback.scenarioSetting.roadType =
                            (CoreDataStructures.RoadType)System.Enum.Parse(typeof(CoreDataStructures.RoadType),
                                cells[10]);

                        feedback.LevelOfDetailFeedback = cells[5];
                        feedback.LevelOfEmpathyFeedback = cells[6];
                        feedback.FrequencyOfUseFeedback = cells[7];

                        sessionSummary.incidentFeedbacks.Add(feedback);
                    }

                    sessionSummaries.Add(sessionSummary);
                }
            }
            
            sessionSummaries.Sort((a, b) => a.sessionIndex.CompareTo(b.sessionIndex)); // sort the session summaries by session index in ascending order


            return sessionSummaries;
        }
    }
}