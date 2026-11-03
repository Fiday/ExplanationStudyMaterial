using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace ContextStudy.RecordingSetup.Helpers
{
    public class CsvWriter : IDisposable
    {
        private readonly string _path;
        private readonly string _delimiter;
        private readonly bool _append;
        private readonly int _bufferSize;
        private readonly List<string> _buffer = new List<string>();
        private StreamWriter _writer;

        public string Path => _path;

        public CsvWriter(string path, string delimiter = ",", bool append = true, int bufferSize = 256)
        {
            _path = path;
            _delimiter = delimiter;
            _append = append;
            _bufferSize = Math.Max(1, bufferSize);

            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            _writer = new StreamWriter(path, append, new UTF8Encoding(false)); // no BOM
        }

        public void WriteRow(params string[] cells) => WriteRow((IEnumerable<string>)cells);

        public void WriteRow(IEnumerable<string> cells)
        {
            var sb = new StringBuilder();
            bool first = true;
            foreach (var c in cells)
            {
                if (!first) sb.Append(_delimiter);
                sb.Append(Escape(c));
                first = false;
            }

            _buffer.Add(sb.ToString());
            if (_buffer.Count >= _bufferSize) Flush();
        }

        public void Flush()
        {
            if (_writer == null || _buffer.Count == 0) return;
            foreach (var line in _buffer) _writer.WriteLine(line);
            _writer.Flush();
            _buffer.Clear();
        }

        private static string Escape(string cell)
        {
            if (cell == null) return "";
            bool mustQuote = cell.Contains("\"") || cell.Contains(",") || cell.Contains("\n") || cell.Contains("\r");
            if (mustQuote)
            {
                string escaped = cell.Replace("\"", "\"\"");
                return "\"" + escaped + "\"";
            }

            return cell;
        }

        public void Dispose()
        {
            try
            {
                Flush();
            }
            catch
            {
                Debug.Log("Failed to flush CSV writer buffer during dispose.");
            }

            try
            {
                _writer?.Dispose();
            }
            catch
            {
                Debug.Log("Failed to dispose CSV writer stream during dispose.");
            }

            //Close stream and release resources

            _writer?.Close();
            _writer = null;
        }
    }
}