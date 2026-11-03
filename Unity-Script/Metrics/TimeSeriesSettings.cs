using UnityEngine;
using System.Globalization;

[CreateAssetMenu(fileName = "TimeSeriesSettings", menuName = "TimeSeries/Settings", order = 1)]
public class TimeSeriesSettings : ScriptableObject
{
    [Header("Output Options")] public bool SaveToMasterCsv = true;
    public bool SaveToIndividualCsv = true;

    [Tooltip("Root folder relative to Application.persistentDataPath.")]
    public string RootFolder = "TimeSeriesLogs";

    [Tooltip("Create a new folder per run (recommended). If false, all runs append to the same folder.")]
    public bool NewFolderPerRun = true;

    [Tooltip("If true, append to existing files instead of overwriting.")]
    public bool AppendIfExists = true;

    [Tooltip("CSV delimiter to use (default ',').")]
    public string Delimiter = ",";

    [Tooltip("Use invariant culture for numeric formatting.")]
    public bool UseInvariantCulture = true;

    [Header("Timing")] [Tooltip("Flush buffered data to disk every N seconds.")]
    public float AutoFlushSeconds = 2f;

    [Tooltip("Maximum rows to buffer before forcing a flush.")]
    public int BufferSize = 256;

    public enum TimestampSource { ScaledGameTime, UnscaledGameTime, SystemDateTimeUtc }
    public TimestampSource TimeSource = TimestampSource.UnscaledGameTime;

    [Header("Session Metadata")] public string ExperimentId = "exp_default";
    public string SessionId = "session_{yyyyMMdd_HHmmss}"; // token formatting supported
    public string ParticipantId = "P000";

    [Header("Master CSV Layout")] [Tooltip("Master CSV uses a tall format: timestamp, logger, metric, value, context (JSON).")]
    public bool MasterTallFormat = true;

    [TextArea] public string AdditionalContextJson = "{}";

    public CultureInfo Culture => UseInvariantCulture ? CultureInfo.InvariantCulture : CultureInfo.CurrentCulture;
}