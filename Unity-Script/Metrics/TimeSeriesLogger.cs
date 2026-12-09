using UnityEngine;
using System;
using System.Collections.Generic;
using System.IO;
using ContextStudy;
using ContextStudy.Explanations;
using ContextStudy.RecordingSetup.Helpers;
using ContextStudy.RecordingSetup.Managers;
using DefaultNamespace;

public abstract class TimeSeriesLogger : MonoBehaviour
{
    [Header("Logger Identity")] public string LoggerName = "logger";

    public Guid tsGuid;
    
    [Header("Columns")] [Tooltip("First column is always timestamp.")]
    public List<string> Columns = new();


    protected CsvWriter Writer;

    protected bool _isRecording = false;


    protected void Awake()
    {
        tsGuid = Guid.NewGuid();
    }

    public virtual void StartRecording()
    {
        if (_isRecording) return;
        SetupWriterIfNeeded();
        _isRecording = true;
    }

    public virtual void StopRecording()
    {
        if (!_isRecording) return;
        _isRecording = false;
        Flush();
        Close();
    }

    public virtual string NameToPath(string folderPath)
    {
        string folder = folderPath;

        string filerName = LoggerName + "_" +
                           GlobalAccessible<SessionManager>.Instance.currentUser.participantId + "_" +
                           GlobalAccessible<SessionManager>.Instance.currentSessionIndex + ".csv";
        string path = Path.Combine(folder, filerName);
        return path;
    }

    protected virtual void Start()
    {
        TimeSeriesManager.Instance.Register(this);
    }

    protected virtual void OnDestroy()
    {
        Writer?.Dispose();
        Writer = null;

        TimeSeriesManager.Instance.Unregister(this);
    }

    protected virtual void SetupWriterIfNeeded()
    {
        if (!TimeSeriesManager.Instance.Settings.SaveToIndividualCsv) return;
        if (Writer != null) return;

        string folder = TimeSeriesManager.Instance.GetSessionFolder();
        string name = NameToPath(folder);

        string path = Path.Combine(folder, name);

        if (File.Exists(path) && !TimeSeriesManager.Instance.Settings.AppendIfExists)
        {
            File.Delete(path);
        }
        
        Writer = new CsvWriter(path);

        if (Columns is { Count: > 0 })
        {
            Writer.WriteRow(Columns);
        }
    }


    /// <summary>
    /// Implement to produce rows at your desired cadence.
    /// </summary>
    protected abstract void Tick();

    protected virtual void Update()
    {
        if (_isRecording)
        {
            Tick();
        }
    }

    protected void LogRow(params object[] cells)
    {
        if (Writer == null) return;
        string[] s = new string[cells.Length];
        var culture = RecordingManager.Instance.Settings.Culture;
        for (int i = 0; i < cells.Length; i++)
        {
            if (cells[i] is IFormattable f) s[i] = f.ToString(null, culture);
            else s[i] = cells[i]?.ToString() ?? string.Empty;
        }

        Writer.WriteRow(s);
    }

    public void Flush() => Writer?.Flush();

    public void Close() => Writer?.Dispose();
}