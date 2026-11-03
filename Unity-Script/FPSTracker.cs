using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using TMPro;
using UnityEngine;
using Debug = UnityEngine.Debug;

public class FPSTracker : MonoBehaviour
{
    public TextMeshProUGUI averageFPS;

    private const int _cacheNumbersAmount = 2000;
    private string[] CachedNumberStrings = new string[_cacheNumbersAmount];
    private int[] _frameRateSamples;
    private int _averageFromAmount = 30;
    private int _averageCounter = 0;

    private int _currentAverage;

    // Start is called once before the first execution of Update after the MonoBehaviour is created
    void Awake()
    {
        {
            for (int i = 0; i < _cacheNumbersAmount; i++)
            {
                CachedNumberStrings[i] = i.ToString();
            }

            _frameRateSamples = new int[_averageFromAmount];
        }
    }

    // Update is called once per frame
    void Update()
    {
        var currentFrame = (int)Mathf.Round(1f / Time.smoothDeltaTime);
        _frameRateSamples[_averageCounter] = currentFrame;

        var average = 0f;
        foreach (var frameRate in _frameRateSamples)
        {
            average += frameRate;
        }

        _currentAverage = (int)Mathf.Round(average / _averageFromAmount);
        _averageCounter = (_averageCounter + 1) % _averageFromAmount;

        if (_currentAverage < 0 || _currentAverage >= _cacheNumbersAmount)
        {
            _currentAverage = 0;
        }

        averageFPS.text = "Average FPS: " + CachedNumberStrings[_currentAverage]; /*switch
        {
            var x when x >= 0 && x < _cacheNumbersAmount => CachedNumberStrings[x],
            var x when x >= _cacheNumbersAmount => $"> {_cacheNumbersAmount}",
            var x when x < 0 => "< 0",
            _ => "?"
        };*/
        /*
      Stopwatch stopwatch = new Stopwatch();

      stopwatch.Start();

      for (int j = 0; j < 1000; j++)
      {
          averageFPS.text = (1.0f / Time.smoothDeltaTime).ToString();
      }

      stopwatch.Stop();
      var deltaTime = stopwatch.Elapsed;
      stopwatch.Reset();

      lastNFps[i] = deltaTime;

      i = (i + 1) % _maxCacheNumbersAmount;
double averageDeltaTime = lastNFps.Average(ts => ts.TotalMilliseconds);


      Debug.Log($"Average FPS over last {_maxCacheNumbersAmount} frames: {averageDeltaTime} ms/frame");*/
    }
}