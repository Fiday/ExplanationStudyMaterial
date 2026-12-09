using System;
using System.Collections.Generic;
using System.Linq;

namespace ContextStudy.RecordingSetup.Helpers
{
    [Serializable]
    public class CsvHeader
    {
        private readonly Dictionary<string, (int, char)> _map;

        public CsvHeader((string, char)[] headerCells)
        {
            _map = new Dictionary<string, (int, char)>(headerCells.Length);
            for (int i = 0; i < headerCells.Length; i++)
            {
                var key = Normalize(headerCells[i].Item1);
                if (string.IsNullOrEmpty(key)) continue;
                _map.TryAdd(key, (i, headerCells[i].Item2));
            }
        }

        public IEnumerable<string> GetColumnNamesForCsv()
        {
            var list = new List<string>(_map.Count);
            list.AddRange(_map.Select(kvp => kvp.Key));

            // accumulate column names in order of their indices
            var ordered = list.Select(name => (name, idx: _map[name].Item1)).OrderBy(t => t.idx).Select(t => t.name);

            return ordered.ToList();
        }

        public bool TryGet(string name, out (int, char) tuple)
            => _map.TryGetValue(Normalize(name), out tuple);

        public int Count => _map.Count;

        private static string Normalize(string s)
            => (s ?? "").Trim().ToLowerInvariant();
    }
}