#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using ContextStudy.Explanations;
using ContextStudy.Explanations.ScriptableObjects;

public static class UserModelCsvImporter
{
    private const string OutputFolder = "Assets/ContextStudy/Explanations/Users";

    // Optional: set a default CSV path inside your project to make “one-click import” possible.
    // Example: "Assets/Data/Pre-study Questionnaire.csv"
    private const string DefaultProjectCsvPath = ""; // leave empty to always pick a file

    [MenuItem("Tools/User Models/Import Pre-study CSV (Append Only)...")]
    public static void ImportAppendOnlyMenu()
    {
        string csvPath = null;

        if (!string.IsNullOrEmpty(DefaultProjectCsvPath))
        {
            var absolute = ToAbsolutePath(DefaultProjectCsvPath);
            if (File.Exists(absolute))
                csvPath = absolute;
        }

        if (string.IsNullOrEmpty(csvPath))
        {
            csvPath = EditorUtility.OpenFilePanel(
                "Select Pre-study Questionnaire CSV",
                Application.dataPath,
                "csv");

            if (string.IsNullOrEmpty(csvPath))
                return;
        }

        ImportAppendOnly(csvPath, OutputFolder);
    }

    [MenuItem("Tools/User Models/Open Output Folder")]
    public static void PingOutputFolder()
    {
        EnsureFolderExists(OutputFolder);
        var obj = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(OutputFolder);
        EditorGUIUtility.PingObject(obj);
        Selection.activeObject = obj;
    }

    /// <summary>
    /// Append-only import:
    /// - Creates a new asset if Participant ID doesn't exist yet
    /// - Skips (does not update) assets that already exist
    /// </summary>
    public static void ImportAppendOnly(string csvPath, string outputFolder)
    {
        if (!File.Exists(csvPath))
        {
            Debug.LogError($"CSV file not found: {csvPath}");
            return;
        }

        EnsureFolderExists(outputFolder);

        var rows = ReadCsv(csvPath);
        if (rows.Count < 2)
        {
            Debug.LogError("CSV must contain a header row and at least one data row.");
            return;
        }

        var header = rows[0];
        var col = BuildHeaderIndex(header);

        // Participant ID column: header contains "ParticipantID"
        int pidCol = FindColumn(col, "ParticipantID");
        if (pidCol < 0)
        {
            Debug.LogError("Could not find ParticipantID column (expected header containing 'ParticipantID').");
            return;
        }

        int ageCol = FindColumn(col, "Age");
        int licenseCol = FindColumn(col, "Driver’s license", "Driver's license", "Drivers license", "Driver license");
        int yearsCol = FindColumn(col, "Years of driving");
        int freqCol = FindColumn(col, "Driving frequency");

        int q7Col = FindColumn(col, "troubleshooting basic tech issues");
        int q8Col = FindColumn(col, "learn new apps", "learn new apps/software");
        int q9Col = FindColumn(col, "common digital terms");

        int q10Col = FindColumn(col, "basic understanding of how AI");
        int q11Col = FindColumn(col, "AI systems can make mistakes");
        int q12Col = FindColumn(col, "training data");
        int q13Col = FindColumn(col, "judge when an AI output");

        int q14Col = FindColumn(col, "comfortable riding in a self-driving car");
        int q15Col = FindColumn(col, "monitor a self-driving car closely");
        int q16Col = FindColumn(col, "behave safely in most situations");

        int created = 0, skippedExisting = 0, skippedInvalid = 0;

        // Cache existing IDs so we can skip quickly even if assets renamed.
        var existingIds = LoadExistingParticipantIds(outputFolder);

        for (int r = 1; r < rows.Count; r++)
        {
            var row = rows[r];
            if (row.Count == 0 || row.All(string.IsNullOrWhiteSpace))
                continue;

            string participantId = GetCell(row, pidCol).Trim();
            if (string.IsNullOrEmpty(participantId))
            {
                skippedInvalid++;
                continue;
            }

            // If a model for this participant already exists, do NOT modify it.
            if (existingIds.Contains(participantId))
            {
                skippedExisting++;
                continue;
            }

            // Create new asset named after Participant ID
            string safeName = MakeSafeFileName(participantId);
            string assetPath = $"{outputFolder}/{safeName}.asset";

            // If the exact filename already exists but contains different participantId, keep it and create unique name
            assetPath = EnsureUniqueAssetPath(assetPath);

            var model = ScriptableObject.CreateInstance<UserModel>();

            // Populate fields for the NEW user only
            model.participantId = participantId;
            model.sessionIndex = 0;

            model.age = MapAge(GetCell(row, ageCol));
            model.drivingExperience = MapDrivingExperience(
                GetCell(row, licenseCol),
                GetCell(row, yearsCol),
                GetCell(row, freqCol));

            float digitalScore = MeanLikert7(
                GetLikert(row, q7Col),
                GetLikert(row, q8Col),
                GetLikert(row, q9Col));
            model.digitalLiteracy = MapDigitalLiteracy(digitalScore);

            float aiScore = MeanLikert7(
                GetLikert(row, q10Col),
                GetLikert(row, q11Col),
                GetLikert(row, q12Col),
                GetLikert(row, q13Col));
            model.aiLiteracy = MapAiLiteracy(aiScore);

            float trustScore = MeanLikert7(
                GetLikert(row, q14Col),
                ReverseLikert7(GetLikert(row, q15Col)),
                GetLikert(row, q16Col));
            model.needsReassurance = MapNeedsReassuranceFromTrust(trustScore);

            model.mentalModelAccuracy = 0.5f; // session 0 default; adjust if you want

            AssetDatabase.CreateAsset(model, assetPath);
            EditorUtility.SetDirty(model);

            existingIds.Add(participantId);
            created++;
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log(
            $"Append-only import complete.\n" +
            $"Created: {created}\n" +
            $"Skipped existing: {skippedExisting}\n" +
            $"Skipped invalid rows: {skippedInvalid}\n" +
            $"Output: {outputFolder}");
    }

    // -------------------------
    // Existing IDs cache
    // -------------------------

    private static HashSet<string> LoadExistingParticipantIds(string folderPath)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // Find all UserModel assets under folderPath
        var guids = AssetDatabase.FindAssets("t:UserModel", new[] { folderPath });
        foreach (var guid in guids)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var model = AssetDatabase.LoadAssetAtPath<UserModel>(path);
            if (model != null && !string.IsNullOrWhiteSpace(model.participantId))
                set.Add(model.participantId.Trim());
        }

        return set;
    }

    // -------------------------
    // Mapping functions (your enums)
    // -------------------------

    private static int MapAge(string ageRaw)
    {
        return int.Parse(ageRaw.Trim());
    }

    private static CoreDataStructures.DrivingExperience MapDrivingExperience(string licenseRaw, string yearsRaw,
        string freqRaw)
    {
        licenseRaw = (licenseRaw ?? "").Trim();
        yearsRaw = (yearsRaw ?? "").Trim();
        freqRaw = (freqRaw ?? "").Trim();

        bool hasLicense =
            licenseRaw.Equals("Yes", StringComparison.OrdinalIgnoreCase) ||
            licenseRaw.Equals("Ja", StringComparison.OrdinalIgnoreCase) ||
            licenseRaw.Equals("1", StringComparison.OrdinalIgnoreCase) ||
            licenseRaw.Equals("true", StringComparison.OrdinalIgnoreCase);

        if (!hasLicense)
            return CoreDataStructures.DrivingExperience.None;

        bool yearsLow = yearsRaw.Contains("0") && yearsRaw.Contains("1"); // "0–1"
        bool yearsMid = yearsRaw.StartsWith("2", StringComparison.OrdinalIgnoreCase) ||
                        yearsRaw.StartsWith("5", StringComparison.OrdinalIgnoreCase);
        bool yearsHigh = yearsRaw.StartsWith("10", StringComparison.OrdinalIgnoreCase) || yearsRaw.Contains("10+");

        bool freqRare =
            freqRaw.Equals("Never", StringComparison.OrdinalIgnoreCase) ||
            freqRaw.Contains("Less than monthly", StringComparison.OrdinalIgnoreCase) ||
            freqRaw.Contains("per month", StringComparison.OrdinalIgnoreCase);

        bool freqDaily = freqRaw.Equals("Daily", StringComparison.OrdinalIgnoreCase);

        if (yearsHigh || freqDaily) return CoreDataStructures.DrivingExperience.High;
        if (yearsMid) return CoreDataStructures.DrivingExperience.Medium;
        if (yearsLow || freqRare) return CoreDataStructures.DrivingExperience.Low;

        return CoreDataStructures.DrivingExperience.Medium;
    }

    private static CoreDataStructures.DigitalLiteracyLevel MapDigitalLiteracy(float score)
    {
        if (score <= 0) return CoreDataStructures.DigitalLiteracyLevel.Medium;
        if (score < 3.5f) return CoreDataStructures.DigitalLiteracyLevel.Low;
        if (score <= 5.0f) return CoreDataStructures.DigitalLiteracyLevel.Medium;
        return CoreDataStructures.DigitalLiteracyLevel.High;
    }

    private static CoreDataStructures.AiLiteracyLevel MapAiLiteracy(float score)
    {
        if (score <= 0) return CoreDataStructures.AiLiteracyLevel.Medium;
        if (score < 3.5f) return CoreDataStructures.AiLiteracyLevel.Low;
        if (score <= 5.0f) return CoreDataStructures.AiLiteracyLevel.Medium;
        return CoreDataStructures.AiLiteracyLevel.High;
    }

    private static CoreDataStructures.NeedsReassurance MapNeedsReassuranceFromTrust(float trustScore)
    {
        // Binary enum: Yes/No
        // low trust => Yes
        if (trustScore <= 0) return CoreDataStructures.NeedsReassurance.No;
        return trustScore < 4.0f ? CoreDataStructures.NeedsReassurance.Yes : CoreDataStructures.NeedsReassurance.No;
    }

    // -------------------------
    // Likert helpers
    // -------------------------

    private static float ReverseLikert7(float v) => (v <= 0) ? 0 : (8f - v);

    private static float MeanLikert7(params float[] values)
    {
        var valid = values.Where(v => v > 0.0f).ToList();
        if (valid.Count == 0) return 0;
        return valid.Average();
    }

    private static float GetLikert(List<string> row, int colIndex)
    {
        if (colIndex < 0) return 0;
        var s = GetCell(row, colIndex).Trim();
        if (float.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out var f))
            return f;
        if (float.TryParse(s.Replace(',', '.'), NumberStyles.Any, CultureInfo.InvariantCulture, out f))
            return f;
        return 0;
    }

    // -------------------------
    // CSV parsing
    // -------------------------

    private static List<List<string>> ReadCsv(string path)
    {
        var lines = File.ReadAllLines(path, Encoding.UTF8);
        var result = new List<List<string>>(lines.Length);

        foreach (var line in lines)
        {
            if (string.IsNullOrWhiteSpace(line))
                continue;
            result.Add(ParseCsvLine(line));
        }

        return result;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var sb = new StringBuilder();
        bool inQuotes = false;

        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];

            if (c == '"')
            {
                if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                {
                    sb.Append('"');
                    i++;
                }
                else
                {
                    inQuotes = !inQuotes;
                }
            }
            else if (c == ',' && !inQuotes)
            {
                fields.Add(sb.ToString());
                sb.Length = 0;
            }
            else
            {
                sb.Append(c);
            }
        }

        fields.Add(sb.ToString());
        return fields;
    }

    // -------------------------
    // Column helpers
    // -------------------------

    private static Dictionary<string, int> BuildHeaderIndex(List<string> header)
    {
        var dict = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (int i = 0; i < header.Count; i++)
        {
            var h = (header[i] ?? "").Trim();
            if (!dict.ContainsKey(h))
                dict[h] = i;
        }

        return dict;
    }

    private static int FindColumn(Dictionary<string, int> headerIndex, params string[] containsAny)
    {
        if (headerIndex == null || containsAny == null || containsAny.Length == 0)
            return -1;

        foreach (var key in containsAny)
            if (headerIndex.TryGetValue(key, out int idx))
                return idx;

        foreach (var kv in headerIndex)
        {
            foreach (var key in containsAny)
            {
                if (kv.Key.IndexOf(key, StringComparison.OrdinalIgnoreCase) >= 0)
                    return kv.Value;
            }
        }

        return -1;
    }

    private static string GetCell(List<string> row, int colIndex)
    {
        if (row == null || colIndex < 0 || colIndex >= row.Count)
            return "";
        return row[colIndex] ?? "";
    }

    // -------------------------
    // Asset/folder helpers
    // -------------------------

    private static void EnsureFolderExists(string folderPath)
    {
        if (AssetDatabase.IsValidFolder(folderPath))
            return;

        var parts = folderPath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || parts[0] != "Assets")
            throw new Exception("Output folder must start with 'Assets/'");

        string current = "Assets";
        for (int i = 1; i < parts.Length; i++)
        {
            string next = $"{current}/{parts[i]}";
            if (!AssetDatabase.IsValidFolder(next))
                AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }

    private static string MakeSafeFileName(string name)
    {
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        return name.Trim();
    }

    private static string EnsureUniqueAssetPath(string assetPath)
    {
        // If file exists, Unity recommends GenerateUniqueAssetPath
        return AssetDatabase.GenerateUniqueAssetPath(assetPath);
    }

    private static string ToAbsolutePath(string projectRelativePath)
    {
        // projectRelativePath starts with "Assets/"
        var projectRoot = Directory.GetParent(Application.dataPath)?.FullName;
        return Path.Combine(projectRoot ?? "", projectRelativePath);
    }
}
#endif