/*using UnityEngine;

public class CustomEventLogger : TimeSeriesLogger
{
    protected override void OnEnable()
    {
        LoggerName = string.IsNullOrEmpty(LoggerName) ? "events" : LoggerName;
        Columns = new System.Collections.Generic.List<string> { "timestamp", "event", "value", "context" };
        base.OnEnable();
    }

    protected override void Tick() { /* event-driven; nothing in Update #1# }

    public void LogEvent(string eventName, double value = 0, string contextJson = "{}")
    {
        double ts = TimeSeriesManager.Instance.Now();
        LogRow(ts, eventName, value, contextJson);
        LogToMaster(eventName, value, contextJson);
    }
}*/