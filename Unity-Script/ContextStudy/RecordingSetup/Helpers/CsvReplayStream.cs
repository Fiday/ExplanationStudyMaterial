using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ContextStudy.RecordingSetup.Recorders;

namespace ContextStudy.RecordingSetup.Helpers
{
    public class CsvReplayStream<T> : IDisposable where T : Recordable, new()
    {
        private readonly FileStream _stream;
        private readonly CultureInfo _culture;
        private readonly char _delimiter;
        private readonly Encoding _encoding;
        private CsvHeader _header;

        // Byte offsets of DATA lines only (header excluded)
        private readonly List<long> _dataLineOffsets = new();

        // Index of the last returned data line. -1 means "before first data line".
        private int _currentDataLineIndex = -1;
        private bool _fullyIndexed;

        public CsvReplayStream(string path, CultureInfo culture, char delimiter)
        {
            _stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            _culture = culture;
            _delimiter = delimiter;
            _encoding = new UTF8Encoding(false);

            SkipUtf8BomIfPresent();
            ReadHeader();
            EnsureFullyIndexed();
        }

        private void SkipUtf8BomIfPresent()
        {
            if (_stream.Length < 3)
                return;

            long originalPos = _stream.Position;

            int b1 = _stream.ReadByte();
            int b2 = _stream.ReadByte();
            int b3 = _stream.ReadByte();

            if (b1 == 0xEF && b2 == 0xBB && b3 == 0xBF)
                return;

            _stream.Seek(originalPos, SeekOrigin.Begin);
        }

        private void ReadHeader()
        {
            if (!TryReadRawLine(out string headerLine) || string.IsNullOrEmpty(headerLine))
                throw new InvalidOperationException("CSV file has no header.");

            var cells = CsvIO.SplitLine(headerLine, _delimiter);
            var headerCells = new (string, char)[cells.Length];

            for (int i = 0; i < cells.Length; i++)
                headerCells[i] = (cells[i], 'S');

            _header = new CsvHeader(headerCells);
        }

        private bool TryReadRawDataLine(out string line, out long lineStartOffset)
        {
            line = null;
            lineStartOffset = -1;

            while (true)
            {
                if (_stream.Position >= _stream.Length)
                    return false;

                long start = _stream.Position;

                if (!TryReadRawLine(out string rawLine))
                    return false;

                if (string.IsNullOrEmpty(rawLine))
                    continue;

                line = rawLine;
                lineStartOffset = start;
                return true;
            }
        }

        private bool TryReadRawLine(out string line)
        {
            line = null;

            if (_stream.Position >= _stream.Length)
                return false;

            using (var ms = new MemoryStream())
            {
                while (true)
                {
                    int value = _stream.ReadByte();
                    if (value == -1)
                        break;

                    if (value == '\n')
                        break;

                    if (value != '\r')
                        ms.WriteByte((byte)value);
                }

                line = _encoding.GetString(ms.ToArray());
                return true;
            }
        }

        private bool TryParseState(string line, out T state)
        {
            state = null;

            if (string.IsNullOrEmpty(line))
                return false;

            string[] row = CsvIO.SplitLine(line, _delimiter);
            state = Recordable.FromCsvRow<T>(row, _header, _culture);
            return state != null;
        }

        private bool EnsureIndexedToLine(int dataLineIndex)
        {
            if (dataLineIndex < 0)
                return false;

            while (_dataLineOffsets.Count <= dataLineIndex)
            {
                if (!TryReadRawDataLine(out _, out long offset))
                    return false;

                _dataLineOffsets.Add(offset);
            }

            return true;
        }

        private void EnsureFullyIndexed()
        {
            if (_fullyIndexed)
                return;

            while (TryReadRawDataLine(out _, out long offset))
            {
                _dataLineOffsets.Add(offset);
            }

            _fullyIndexed = true;
        }

        private bool TryReadStateAtIndexedOffset(long offset, out T state)
        {
            state = null;

            _stream.Seek(offset, SeekOrigin.Begin);

            if (!TryReadRawLine(out string line))
                return false;

            return TryParseState(line, out state);
        }

        private bool TryReadDataLineAtIndexInternal(int dataLineIndex, bool updateCurrentIndex, out T state)
        {
            state = null;

            if (dataLineIndex < 0)
                return false;

            if (!EnsureIndexedToLine(dataLineIndex))
                return false;

            if (!TryReadStateAtIndexedOffset(_dataLineOffsets[dataLineIndex], out state))
                return false;

            if (updateCurrentIndex)
                _currentDataLineIndex = dataLineIndex;

            return true;
        }

        public bool TryReadNext(out T state)
        {
            return TryReadDataLineAtIndexInternal(_currentDataLineIndex + 1, true, out state);
        }

        public bool TryReadPrevious(out T state)
        {
            return TryReadDataLineAtIndexInternal(_currentDataLineIndex - 1, true, out state);
        }

        public bool TryReadAtDataLine(int dataLineIndex, out T state)
        {
            return TryReadDataLineAtIndexInternal(dataLineIndex, true, out state);
        }

        public bool TryReadAtTime(double targetTime, out T state)
        {
            state = null;

            if (_dataLineOffsets.Count == 0)
                return false;

            int left = 0;
            int right = _dataLineOffsets.Count - 1;
            int bestIndex = -1;

            while (left <= right)
            {
                int mid = left + (right - left) / 2;

                if (!TryReadDataLineAtIndexInternal(mid, false, out T midState))
                    return false;

                if (midState.timeStamp <= targetTime)
                {
                    bestIndex = mid;
                    left = mid + 1;
                }
                else
                {
                    right = mid - 1;
                }
            }

            if (bestIndex == -1)
                return false;

            return TryReadDataLineAtIndexInternal(bestIndex, true, out state);
        }

        public bool TryReadNStepsAround(double targetTime, int stepCount, out T[] states)
        {
            states = null;

            if (stepCount < 0)
                return false;
            

            if (_dataLineOffsets.Count == 0)
                return false;

            int left = 0;
            int right = _dataLineOffsets.Count - 1;
            int bestIndex = -1;

            while (left <= right)
            {
                int mid = left + (right - left) / 2;

                if (!TryReadDataLineAtIndexInternal(mid, false, out T midState))
                    return false;

                if (midState.timeStamp <= targetTime)
                {
                    bestIndex = mid;
                    left = mid + 1;
                }
                else
                {
                    right = mid - 1;
                }
            }

            if (bestIndex == -1)
                return false;

            int startIndex = Math.Max(0, bestIndex - stepCount);
            int endIndex = Math.Min(_dataLineOffsets.Count - 1, bestIndex + stepCount);

            List<T> result = new List<T>(endIndex - startIndex + 1);

            for (int i = startIndex; i <= endIndex; i++)
            {
                if (TryReadDataLineAtIndexInternal(i, false, out T rowState))
                    result.Add(rowState);
            }

            states = result.ToArray();

            // Set current position to the center match, not the last looped item.
            _currentDataLineIndex = bestIndex;
            return states.Length > 0;
        }

        public void Dispose()
        {
            _stream?.Dispose();
        }
    }
}