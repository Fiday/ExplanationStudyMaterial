using UnityEngine;
using System;
using System.Collections.Generic;
using System.IO;
using ContextStudy;
using ContextStudy.RecordingSetup.Helpers;
using ContextStudy.RecordingSetup.Managers;
using DefaultNamespace;
using static Utils.Utils;

public class TimeSeriesManager : GlobalAccessible<TimeSeriesManager>
{
    public bool StartRecordersOnStart = true;

    [Header("Settings")] public TimeSeriesSettings Settings;

    [Header("Runtime")] [SerializeField] private string _sessionFolder;

    private CsvWriter _masterWriter;
    private float _nextAutoFlush;

    private readonly List<TimeSeriesLogger> _loggers = new();

    public float Now;

    public void StartRecorders()
    {
        if (_loggers.Count == 0)
        {
            return;
        }

        if (!Settings)
        {
            Settings = ScriptableObject.CreateInstance<TimeSeriesSettings>();
        }

        _sessionFolder = GetSessionFolder();
        
        _nextAutoFlush = Time.realtimeSinceStartup + Math.Max(0.1f, Settings.AutoFlushSeconds);
        foreach (var t in _loggers) t.StartRecording();
    }


    private void Start()
    {
        // wait for one frame so all start methods have run and loggers have registered
        if (StartRecordersOnStart)
        {
            StartCoroutine(RunAfterFrames(2, StartRecorders));
        }
    }

    public string GetSessionFolder()
    {
        string root = Path.Combine(Application.streamingAssetsPath, _sessionFolder);
        if (!Directory.Exists(root))
        {
            Directory.CreateDirectory(root);
        }

        return root;
    }

    private string ResolveTokens(string template)
    {
        string result = template;
        result = result.Replace("{yyyyMMdd_HHmmss}", DateTime.UtcNow.ToString("yyyyMMdd_HHmmss"));
        result = result.Replace("{ticks}", DateTime.UtcNow.Ticks.ToString());
        return result;
    }

    public void Register(TimeSeriesLogger logger)
    {
        if (!_loggers.Contains(logger)) _loggers.Add(logger);
    }

    public void Unregister(TimeSeriesLogger logger)
    {
        _loggers.Remove(logger);
    }

    private void Update()
    {
        Now = Time.unscaledTime;
        if (Time.realtimeSinceStartup >= _nextAutoFlush)
        {
            FlushAll();
            _nextAutoFlush = Time.realtimeSinceStartup + Math.Max(0.1f, Settings.AutoFlushSeconds);
        }
    }


    public void WriteMaster(string loggerName, string metric, string value, string contextJson = "{}")
    {
        if (_masterWriter == null) return;
        string ts = TimeGiver.Instance.GetCurrentTime().ToString(Settings.Culture);
        _masterWriter.WriteRow(ts, loggerName, metric, value, string.IsNullOrEmpty(contextJson) ? "{}" : contextJson);
    }

    public void FlushAll()
    {
        _masterWriter?.Flush();
        foreach (var logger in _loggers) logger.Flush();
    }

    private void OnApplicationQuit()
    {
        if (_loggers.Count == 0)
        {
            foreach (var logger in _loggers)
            {
                logger.StopRecording();
            }
            
        }
        FlushAll();
        _masterWriter?.Dispose();
    }
}