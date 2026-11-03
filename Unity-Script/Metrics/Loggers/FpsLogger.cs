using UnityEngine;

public class FpsLogger : TimeSeriesLogger
{
    [Header("FPS Settings")] public float SampleInterval = 0.5f;
    private float _accum;
    private int _frames;
    private float _nextSample;

    protected override void Tick()
    {
        _accum += Time.unscaledDeltaTime;
        _frames++;

        if (Time.unscaledTime >= _nextSample)
        {
            float fps = _frames / Mathf.Max(0.0001f, _accum);
            double ts = TimeSeriesManager.Instance.Now;

            // per-file row
            LogRow(ts, fps);

            _accum = 0f;
            _frames = 0;
            _nextSample = Time.unscaledTime + Mathf.Max(0.05f, SampleInterval);
        }
    }
}