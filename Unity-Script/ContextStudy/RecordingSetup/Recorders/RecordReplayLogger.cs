using System;
using System.Globalization;
using System.IO;
using ContextStudy.RecordingSetup.Helpers;
using ContextStudy.RecordingSetup.Managers;
using UnityEngine;
using System.Collections.Generic;
using System.Text;
using ContextStudy.Explanations;

namespace ContextStudy.RecordingSetup.Recorders
{
    public abstract class RecordReplayLogger<T> : RecordReplayLoggerBase
        where T : Recordable, new()
    {
        private bool _isReplaying;

        [SerializeField] protected CsvHeader header;
        public bool distinctValuesOnly = false;
        public CsvReplayStream<T> _replayStream;
        private T _currentA;
        private T _currentB;
        private bool _hasA;
        private bool _hasB;

        public override Type StateType => typeof(T);
        public RingBuffer<T> RecordedDataBuffer = new(1024);


        protected override void Start()
        {
            header = Recordable.BuildHeader<T>();

            RecordingManager.Instance.Register(this, TimeGiver.Instance.GetCurrentTime());

            if (RecReplayManager.Instance.isRecording)
            {
                Debug.Log($"{name}: Starting recording on start");
                StartRecording();
            }
        }

        protected override void OnDestroy()
        {
            if (_isReplaying) StopReplay();

            Writer?.Dispose();
            Writer = null;

            _replayStream?.Dispose();
            _replayStream = null;

            RecordingManager.Instance.Unregister(this,
                TimeGiver.Instance.Now() == 0 ? TimeGiver.Instance.GetStopTime() : TimeGiver.Instance.GetCurrentTime());
        }

        protected override void SetupWriterIfNeeded()
        {
            if (Writer != null) return;

            string folder = RecordingManager.Instance.GetStreamingAssetsSessionFolder();
            string name = NameToPath(folder);
            
            string path = folder + name; //Path.Combine(folder, name);
            Writer = new CsvWriter(path);

            // Write header
            WriteHeader();
        }

        public override string NameToPath(string folderPath)
        {
            string filerName = LoggerName + "_" + tsGuid + ".csv";
            return Path.Combine(/*folderPath,*/ "\\", filerName);
        }

        // ----- Recording side -----

        protected abstract T CaptureState();
        protected sealed override void Tick() => RecordTick();

        private void RecordTick()
        {
            T state = CaptureState();
            if (state == null) return;

            WriteState(state);
        }

        private void WriteHeader()
        {
            if (header == null) return;
            Writer?.WriteRow(header.GetColumnNamesForCsv());
        }

        private void WriteState(T state)
        {
            Writer?.WriteRow(state.ToCsvRow(culture));
        }

        protected virtual void OnRecordingStopped()
        {
        }

        protected virtual void OnRecordingStarted()
        {
        }

        protected virtual void OnReplayStarted()
        {
        }

        protected virtual void OnReplayStopped()
        {
        }

        protected virtual void OnDoneReplay()
        {
            _replayStream?.Dispose();
            _replayStream = null;
        }
        
        public override void StartRecording()
        {
            base.StartRecording();
            OnRecordingStarted();
        }


        public override void StartReplay()
        {
            StopReplay();

            SetUpReplayStream();

            _hasA = _replayStream.TryReadNext(out _currentA);
            _hasB = _replayStream.TryReadNext(out _currentB);

            if (!_hasA)
            {
                _replayStream.Dispose();
                _replayStream = null;
                return;
            }

            _isReplaying = true;
            OnReplayStarted();
        }

        public void SetUpReplayStream()
        {
            string path =   RecordingManager.Instance.GetStreamingAssetsSessionFolder() + "/Scenario" +
                            SessionManager.Instance.currentScenarioIndex + RelativReplayFilePath;
            if (string.IsNullOrEmpty(path))
                return;

            char delimiter = RecordingManager.Instance.Settings.Delimiter.Length > 0
                ? RecordingManager.Instance.Settings.Delimiter[0]
                : ',';

            _replayStream = new CsvReplayStream<T>(path, culture, delimiter);
        }

        public override void StopReplay()
        {
            if (!_isReplaying && _replayStream == null)
                return;
            OnReplayStopped();
        }

        protected override void Update()
        {
            base.Update();
            if (!_isReplaying) return;
            if (!distinctValuesOnly)
            {
                ReplayTick();
            }
            else
            {
                ReplayTickDistinct();
            }
        }

        private void ReplayTick()
        {
            if (!_hasA)
                return;

            double replayTime = TimeGiver.Instance.GetCurrentTime();

            if (!_hasB)
            {
                ApplyInterpolated(_currentA, _currentA, 0f);
                StopReplay();
                OnDoneReplay();
                return;
            }

            while (_hasB && replayTime >= _currentB.timeStamp)
            {
                _currentA = _currentB;
                _hasA = true;

                if (_replayStream.TryReadNext(out var nextState))
                {
                    _currentB = nextState;
                    _hasB = true;
                }
                else
                {
                    _currentB = null;
                    _hasB = false;
                    break;
                }
            }

            if (!_hasB)
            {
                ApplyInterpolated(_currentA, _currentA, 0f);
                StopReplay();
                OnDoneReplay();
                return;
            }

            double dt = _currentB.timeStamp - _currentA.timeStamp;
            float t = dt <= 1e-9
                ? 0f
                : (float)((replayTime - _currentA.timeStamp) / dt);

            t = Mathf.Clamp01(t);

            ApplyInterpolated(_currentA, _currentB, t);
        }

        private void ReplayTickDistinct()
        {
            if (!_hasA)
                return;

            double replayTime = TimeGiver.Instance.GetCurrentTime();

            while (_hasB && replayTime >= _currentB.timeStamp)
            {
                if (!_currentA.Equals(_currentB))
                {
                    ApplyDistinct(_currentB, (float)(replayTime - _currentB.timeStamp));
                }

                _currentA = _currentB;
                _hasA = true;

                if (_replayStream.TryReadNext(out var nextState))
                {
                    _currentB = nextState;
                    _hasB = true;
                }
                else
                {
                    _currentB = null;
                    _hasB = false;
                    break;
                }
            }
        }


        public abstract void ApplyInterpolated(T a, T b, float t);
        public abstract void ApplyDistinct(T a, float t);
    }
}