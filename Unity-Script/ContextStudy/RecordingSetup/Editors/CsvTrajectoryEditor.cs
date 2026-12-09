using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ContextStudy.RecordingSetup.Recorders;
using UnityEngine;

namespace ContextStudy.RecordingSetup.Editors
{
    public class CsvTrajectoryEditor : MonoBehaviour
    {
        [Header("Input")] public string csvFilePath;

        [Header("Output")] public string outputFileName;

        [Tooltip("Prefab for surrounding rows.")]
        public GameObject mockEntryPrefab;

        [Header("Line Rendering")] public bool linesOnlyVisibleWindow = true;

// parsed data
        private string[] _header;
        private readonly List<string[]> _rows = new();

// column indices
        private int _iTime = -1;
        private int _iPosX = -1;
        private int _iPosY = -1;
        private int _iPosZ = -1;
        private int _iRotX = -1;
        private int _iRotY = -1;
        private int _iRotZ = -1;


        RecordReplayLoggerBase logger; // optional, just for convenience to jump to current time

        [Header("Display Window")] [Tooltip("How many rows before the current to show.")]
        public int showBefore = 500;

        [Tooltip("How many rows after the current to show.")]
        public int showAfter = 500;

        [Header("Column Names (must match header row)")]
        public string colTime = "timestamp";

        public string colPosX = "pos_x";
        public string colPosY = "pos_y";
        public string colPosZ = "pos_z";
        public string colRotX = "rot_x";
        public string colRotY = "rot_y";
        public string colRotZ = "rot_z";

        [Header("Prefabs")] [Tooltip("Prefab for the CURRENT row (this one you edit in Play Mode).")]
        public GameObject currentEntryPrefab;

        [Header("Debug Lines")] public bool drawLines = true;

        [Header("Neighbor Influence (Curve-like editing)")]
        public bool moveNeighborsWhenDragging = true;

        [Tooltip("How many rows before current are influenced by your drag.")]
        public int influenceBefore = 40;

        [Tooltip("How many rows after current are influenced by your drag.")]
        public int influenceAfter = 40;

        [Tooltip("Weight falloff by distance (x=0 is current row, x=1 is far edge).")]
        public AnimationCurve influenceFalloff = AnimationCurve.EaseInOut(0, 1, 1, 0);
        
        [Tooltip("How many smoothing iterations to run after a drag delta is detected.")]
        public int smoothingIterations = 2;

        [Range(0f, 1f)] [Tooltip("How strong smoothing is per iteration (0=off, 1=strong).")]
        public float smoothingStrength = 0.35f;
        
        private string _status = "Not loaded yet...";
        public int CurrentIndex => currentIndex;
        public string Status => _status;
        
        List<int> editedIndices = new List<int>();
        
        // Column indices

        // Current index
        [SerializeField] private int currentIndex = 0;

        // Scene objects
        private GameObject _currentGO;
        private readonly Dictionary<int, GameObject> _mockGOs = new();

        // Caching / parsing
        private static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        private Vector3 _lastCurrentPos;
        private Quaternion _lastCurrentRot;
        private bool _haveLastCurrentTransform;
        private bool _loaded;
        private string _resolvedLoadedPath;

        private void Start()
        {
            if (!Application.isPlaying)
                return;

            if (!_loaded)
            {
                LoadCsv();
                SpawnOrRefreshAll();
            }
        }

        private void Update()
        {
            if (!Application.isPlaying)
                return;


            if (_rows.Count == 0) return;

            if (_currentGO)
            {
                if (!_haveLastCurrentTransform)
                {
                    _lastCurrentPos = _currentGO.transform.position;
                    _lastCurrentRot = _currentGO.transform.rotation;
                    _haveLastCurrentTransform = true;
                }

                Vector3 newPos = _currentGO.transform.position;
                Quaternion newRot = _currentGO.transform.rotation;

                Vector3 deltaPos = newPos - _lastCurrentPos;
                bool moved = deltaPos.sqrMagnitude > 0.0000001f;

                if (moveNeighborsWhenDragging && moved)
                {
                    ApplyDeltaToNeighbors(deltaPos);

                    foreach (var index in editedIndices.Where(index => index != currentIndex))
                    {
                        if (_mockGOs.TryGetValue(index, out GameObject go) && go)
                            RotateGoToAlignWithTrajectory(index, go);
                    }
                }

                WriteCurrentTransformToRow();

                _lastCurrentPos = newPos;
                _lastCurrentRot = newRot;
            }

            if (drawLines)
                DrawTrajectoryLines();
        }

        public void JumpToIndex(int index)
        {
            SetCurrentIndex(index);
        }
        
        public void NextEntry()
        {
            if (_rows.Count == 0) return;
            SetCurrentIndex(currentIndex + 1);
        }

        public void PreviousEntry()
        {
            if (_rows.Count == 0) return;
            SetCurrentIndex(currentIndex - 1);
        }

        public void LoadCsvFromPath(string absoluteOrRelativePath, double focusTime = -1.0)
        {
            csvFilePath = absoluteOrRelativePath;

            LoadCsv();
            SpawnOrRefreshAll();

            if (focusTime >= 0.0)
                JumpToClosestTime(focusTime);
        }

        public void JumpToClosestTime(double time)
        {
            if (_rows.Count == 0)
            {
                _status = "No rows loaded.";
                return;
            }

            if (_iTime < 0)
            {
                _status = $"Time column '{colTime}' not found.";
                return;
            }

            int bestIndex = 0;
            double bestDist = double.MaxValue;

            for (int i = 0; i < _rows.Count; i++)
            {
                double rowTime = ParseDoubleSafe(_rows[i][_iTime]);
                double dist = Math.Abs(rowTime - time);

                if (dist < bestDist)
                {
                    bestDist = dist;
                    bestIndex = i;
                }
            }

            SetCurrentIndex(bestIndex);
            _status = $"Jumped to closest row at t={time:F3}, row={bestIndex}";
        }

        public void SaveCsvCopy()
        {
            if (_rows.Count == 0)
            {
                _status = "No rows to save.";
                return;
            }

            if (_currentGO)
                WriteCurrentTransformToRow();

            string fileName = outputFileName;
            if (string.IsNullOrWhiteSpace(fileName))
            {
                string baseName = Path.GetFileNameWithoutExtension(string.IsNullOrWhiteSpace(_resolvedLoadedPath)
                    ? csvFilePath
                    : _resolvedLoadedPath);
                fileName = $"{baseName}_edited_{DateTime.Now:yyyyMMdd_HHmmss}.csv";
            }

            string outPath = Path.IsPathRooted(fileName)
                ? fileName
                : Path.Combine(Application.dataPath, fileName);

            WriteCsvToPath(outPath);
            _status = $"Saved CSV copy to: {outPath}";
            Debug.Log(_status);
        }

        public void SaveInPlace()
        {
            if (_rows.Count == 0)
            {
                _status = "No rows to save.";
                return;
            }

            if (_currentGO)
                WriteCurrentTransformToRow();

            if (string.IsNullOrWhiteSpace(_resolvedLoadedPath))
            {
                _status = "No loaded path available for in-place save.";
                return;
            }

            WriteCsvToPath(_resolvedLoadedPath);
            _status = $"Saved in place: {_resolvedLoadedPath}";
            Debug.Log(_status);
        }

        private void WriteCsvToPath(string path)
        {
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", _header));
            for (int i = 0; i < _rows.Count; i++)
                sb.AppendLine(string.Join(",", _rows[i]));

            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
        }

        private void SetCurrentIndex(int newIndex)
        {
            if (_rows.Count == 0) return;

            newIndex = Mathf.Clamp(newIndex, 0, _rows.Count - 1);

            if (_currentGO != null)
                WriteCurrentTransformToRow();

            currentIndex = newIndex;
            SpawnOrRefreshAll();
            _status = $"Viewing row {currentIndex}/{Mathf.Max(0, _rows.Count - 1)}";
        }
        
        
        public string SaveWorkingCopy(string outputFolder, string baseFileName = null)
        {
            if (_rows.Count == 0)
            {
                _status = "No rows to save.";
                return null;
            }

            if (_currentGO)
                WriteCurrentTransformToRow();

            Directory.CreateDirectory(outputFolder);

            string baseName = string.IsNullOrWhiteSpace(baseFileName)
                ? Path.GetFileNameWithoutExtension(
                    string.IsNullOrWhiteSpace(_resolvedLoadedPath) ? csvFilePath : _resolvedLoadedPath)
                : baseFileName;

            string outPath = Path.Combine(
                outputFolder,
                $"{baseName}_edited_{DateTime.Now:yyyyMMdd_HHmmss}.csv");

            WriteCsvToPath(outPath);
            _status = $"Saved working copy to: {outPath}";
            Debug.Log(_status);

            return outPath;
        }

        private void SpawnOrRefreshAll()
        {
            if (_rows.Count == 0) return;

            if (!_currentGO)
            {
                if (!currentEntryPrefab)
                {
                    Debug.LogError("currentEntryPrefab is not assigned.");
                    _status = "currentEntryPrefab missing.";
                    return;
                }

                _currentGO = Instantiate(currentEntryPrefab, Vector3.zero, Quaternion.identity);
                _currentGO.name = "CurrentEntry";
            }

            ApplyRowToTransform(currentIndex, _currentGO.transform);

            _lastCurrentPos = _currentGO.transform.position;
            _lastCurrentRot = _currentGO.transform.rotation;
            _haveLastCurrentTransform = true;

            RefreshMockWindow();
        }

        private void RefreshMockWindow()
        {
            if (mockEntryPrefab == null)
            {
                Debug.LogError("mockEntryPrefab is not assigned.");
                _status = "mockEntryPrefab missing.";
                return;
            }

            int min = Mathf.Max(0, currentIndex - showBefore);
            int max = Mathf.Min(_rows.Count - 1, currentIndex + showAfter);

            var toRemove = new List<int>();
            foreach (var kvp in _mockGOs)
            {
                int idx = kvp.Key;
                if (idx < min || idx > max || idx == currentIndex)
                    toRemove.Add(idx);
            }

            foreach (int idx in toRemove)
            {
                if (_mockGOs[idx]) Destroy(_mockGOs[idx]);
                _mockGOs.Remove(idx);
            }

            for (int i = min; i <= max; i++)
            {
                if (i == currentIndex) continue;

                if (!_mockGOs.TryGetValue(i, out GameObject go) || go == null)
                {
                    go = Instantiate(mockEntryPrefab, Vector3.zero, Quaternion.identity);
                    go.name = $"MockEntry_{i}";
                    _mockGOs[i] = go;
                }

                ApplyRowToTransform(i, go.transform);
            }
        }

        private void DrawTrajectoryLines()
        {
            int min = 0;
            int max = _rows.Count - 1;

            if (linesOnlyVisibleWindow)
            {
                min = Mathf.Max(0, currentIndex - showBefore);
                max = Mathf.Min(_rows.Count - 1, currentIndex + showAfter);
            }

            for (int i = min; i < max; i++)
            {
                Vector3 a = GetWorldPosForIndex(i);
                Vector3 b = GetWorldPosForIndex(i + 1);
                Debug.DrawLine(a, b , Color.green);
            }
        }

        private Vector3 GetWorldPosForIndex(int idx)
        {
            if (idx == currentIndex && _currentGO)
                return _currentGO.transform.position;

            if (_mockGOs.TryGetValue(idx, out GameObject go) && go)
                return go.transform.position;

            return ReadRowPosition(idx);
        }

        private void ApplyRowToTransform(int rowIndex, Transform t)
        {
            t.position = ReadRowPosition(rowIndex);
            t.rotation = Quaternion.Euler(ReadRowRotationEuler(rowIndex));
        }

        private void WriteCurrentTransformToRow()
        {
            if (!_currentGO || _rows.Count == 0) return;

            var row = _rows[currentIndex];

            Vector3 p = _currentGO.transform.position;
            Vector3 e = _currentGO.transform.rotation.eulerAngles;

            row[_iPosX] = p.x.ToString("G9", CI);
            row[_iPosY] = p.y.ToString("G9", CI);
            row[_iPosZ] = p.z.ToString("G9", CI);

            row[_iRotX] = e.x.ToString("G9", CI);
            row[_iRotY] = e.y.ToString("G9", CI);
            row[_iRotZ] = e.z.ToString("G9", CI);
        }

        private void SmoothTrajectorySegment()
        {
            int start =  Mathf.Max(0, currentIndex - influenceBefore);
            int end = Mathf.Min(_rows.Count - 1, currentIndex + influenceAfter);

            if (end - start < 2) return;

            for (int iter = 0; iter < smoothingIterations; iter++)
            {
                Vector3[] pos = new Vector3[end - start + 1];
                for (int i = start; i <= end; i++)
                    pos[i - start] = (i == currentIndex && _currentGO)
                        ? _currentGO.transform.position
                        : ReadRowPosition(i);

                for (int i = start + 1; i <= end - 1; i++)
                {
                    if (i == currentIndex) continue;

                    Vector3 prev = pos[(i - 1) - start];
                    Vector3 curr = pos[i - start];
                    Vector3 next = pos[(i + 1) - start];

                    Vector3 target = (prev + next) * 0.5f;
                    Vector3 smoothed = Vector3.Lerp(curr, target, smoothingStrength);

                    var row = _rows[i];
                    row[_iPosX] = smoothed.x.ToString("G9", CI);
                    row[_iPosY] = smoothed.y.ToString("G9", CI);
                    row[_iPosZ] = smoothed.z.ToString("G9", CI);

                    if (_mockGOs.TryGetValue(i, out GameObject go) && go)
                        go.transform.position = smoothed;
                }
            }
        }

        private void ApplyDeltaToNeighbors(Vector3 deltaPos)
        {
            int min = Mathf.Max(0, currentIndex - influenceBefore);
            int max = Mathf.Min(_rows.Count - 1, currentIndex + influenceAfter);

            for (int i = min; i < currentIndex; i++)
            {
                int dist = currentIndex - i; // 1 = immediate neighbor
                float w = EvaluateNeighborWeight(dist, influenceBefore, false);
                ApplyDeltaToRowAndGo(i, deltaPos * w);
                
            }

            for (int i = currentIndex + 1; i <= max; i++)
            {
                int dist = i - currentIndex; // 1 = immediate neighbor
                float w = EvaluateNeighborWeight(dist, influenceAfter, true);
                ApplyDeltaToRowAndGo(i, deltaPos * w);
            }

            RefreshMockWindow();
        }

        private float EvaluateNeighborWeight(int distanceFromCurrent, int maxInfluence, bool isAfter)
        {
            if (maxInfluence <= 0)
                return 0f;

            if (distanceFromCurrent <= 1)
                return 1f;

            if (maxInfluence == 1)
                return 1f;
            
            float x = Mathf.InverseLerp(1f, maxInfluence, distanceFromCurrent);

            float w = influenceFalloff.Evaluate(x);

            w = Mathf.Clamp01(w);

            return w;
        }

        private void ApplyDeltaToRowAndGo(int idx, Vector3 posDelta)
        {
            Vector3 p = ReadRowPosition(idx) + posDelta;

            var row = _rows[idx];
            row[_iPosX] = p.x.ToString("G9", CI);
            row[_iPosY] = p.y.ToString("G9", CI);
            row[_iPosZ] = p.z.ToString("G9", CI);

            if (_mockGOs.TryGetValue(idx, out GameObject go) && go)
            {
                go.transform.position = p;
            }
            
            editedIndices.Add(idx);
        }
        
        private void RotateGoToAlignWithTrajectory(int idx, GameObject go)
        {
            if (idx < 0 || idx >= _rows.Count - 1)
                return;

            Vector3 currentPos = ReadRowPosition(idx);
            Vector3 nextPos = ReadRowPosition(idx + 1);
            Vector3 direction = (nextPos - currentPos).normalized;

            if (direction.sqrMagnitude > 0.000001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(direction);
                go.transform.rotation = targetRot;
            }
            // set row rotation 
            
            var row = _rows[idx];
            
            Vector3 e = go.transform.rotation.eulerAngles;
            row[_iRotX] = e.x.ToString("G9", CI);
            row[_iRotY] = e.y.ToString("G9", CI);
            row[_iRotZ] = e.z.ToString("G9", CI);
            
        }
        
        private void LoadCsv()
        {
            string csvText = null;
            _resolvedLoadedPath = null;

            string path = csvFilePath;
            /*
            if (!Path.IsPathRooted(path))
                path = Path.Combine(Application.dataPath, csvFilePath);
                */

            if (!File.Exists(path))
            {
                Debug.LogError($"CSV not found at: {path}");
                _status = $"CSV not found at: {path}";
                _loaded = false;
                return;
            }

            csvText = File.ReadAllText(path, Encoding.UTF8);
            _resolvedLoadedPath = path;


            ParseCsvText(csvText);
            ResolveColumnIndices();
            currentIndex = Mathf.Clamp(currentIndex, 0, Mathf.Max(0, _rows.Count - 1));

            _loaded = _rows.Count > 0;
            _status = $"Loaded CSV rows: {_rows.Count}";
            Debug.Log(_status);
        }

        private void ParseCsvText(string text)
        {
            _rows.Clear();
            _header = null;

            string[] lines = text.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length < 2)
            {
                Debug.LogError("CSV does not contain enough lines.");
                _status = "CSV does not contain enough lines.";
                return;
            }

            _header = SplitLine(lines[0]);
            for (int i = 1; i < lines.Length; i++)
            {
                var cols = SplitLine(lines[i]);

                if (cols.Length != _header.Length)
                {
                    Array.Resize(ref cols, _header.Length);
                    for (int c = 0; c < cols.Length; c++)
                        cols[c] = cols[c] ?? "";
                }

                _rows.Add(cols);
            }
        }

        private string[] SplitLine(string line)
        {
            return line.Split(',');
        }

        private void ResolveColumnIndices()
        {
            _iTime = FindColOptional(colTime);

            _iPosX = FindCol(colPosX);
            _iPosY = FindCol(colPosY);
            _iPosZ = FindCol(colPosZ);
            _iRotX = FindCol(colRotX);
            _iRotY = FindCol(colRotY);
            _iRotZ = FindCol(colRotZ);

            if (_iPosX < 0 || _iPosY < 0 || _iPosZ < 0 || _iRotX < 0 || _iRotY < 0 || _iRotZ < 0)
            {
                Debug.LogError("Missing required columns.");
                _status = "Missing required columns.";
            }
        }

        private int FindCol(string name)
        {
            for (int i = 0; i < _header.Length; i++)
            {
                if (string.Equals(_header[i], name, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            Debug.LogError($"Column not found: {name}");
            return -1;
        }

        private int FindColOptional(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return -1;

            for (int i = 0; i < _header.Length; i++)
            {
                if (string.Equals(_header[i], name, StringComparison.OrdinalIgnoreCase))
                    return i;
            }

            return -1;
        }

        private Vector3 ReadRowPosition(int idx)
        {
            var r = _rows[idx];
            return new Vector3(
                ParseFloatSafe(r[_iPosX]),
                ParseFloatSafe(r[_iPosY]),
                ParseFloatSafe(r[_iPosZ])
            );
        }

        private Vector3 ReadRowRotationEuler(int idx)
        {
            var r = _rows[idx];
            return new Vector3(
                ParseFloatSafe(r[_iRotX]),
                ParseFloatSafe(r[_iRotY]),
                ParseFloatSafe(r[_iRotZ])
            );
        }

        private float ParseFloatSafe(string s)
        {
            if (float.TryParse(s, NumberStyles.Float, CI, out float v))
                return v;
            return 0f;
        }

        private double ParseDoubleSafe(string s)
        {
            if (double.TryParse(s, NumberStyles.Float, CI, out double v))
                return v;
            return 0.0;
        }
    }
}