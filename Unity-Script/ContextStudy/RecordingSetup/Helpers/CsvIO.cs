using System.Collections.Generic;
using System.IO;
using System.Text;

namespace ContextStudy.RecordingSetup.Helpers
{
    public static class CsvIO
    {
        /*public static List<string[]> ReadRows(string path, string delimiter = ",")
        {
            var rows = new List<string[]>();
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return rows;

            char delim = string.IsNullOrEmpty(delimiter) ? ',' : delimiter[0];

            using var sr = new StreamReader(path);
            while (!sr.EndOfStream)
            {
                var line = sr.ReadLine();
                if (line == null) break;
                if (line.Length == 0) continue;
                rows.Add(SplitLine(line, delim));
            }

            return rows;
        }*/

        public static List<string[]> ReadRows(string path, string delimiter = ",")
        {
            var rows = new List<string[]>();
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
                return rows;

            char delim = string.IsNullOrEmpty(delimiter) ? ',' : delimiter[0];

            using var sr = new StreamReader(path);
            var recordBuilder = new StringBuilder();

            while (!sr.EndOfStream)
            {
                string? line = sr.ReadLine();
                if (line == null)
                    break;

                if (recordBuilder.Length > 0)
                    recordBuilder.Append('\n'); // preserve embedded line breaks

                recordBuilder.Append(line);

                string currentRecord = recordBuilder.ToString();

                // Only parse once we have a complete CSV record
                if (!HasCompleteQuotedFields(currentRecord))
                    continue;

                if (currentRecord.Length > 0)
                    rows.Add(SplitCsvLine(currentRecord, delim));

                recordBuilder.Clear();
            }

            // Handle a final unfinished record if needed
            if (recordBuilder.Length > 0)
            {
                rows.Add(SplitCsvLine(recordBuilder.ToString(), delim));
            }

            return rows;
        }

        private static bool HasCompleteQuotedFields(string text)
        {
            bool inQuotes = false;

            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '"')
                {
                    // Escaped quote ("")
                    if (inQuotes && i + 1 < text.Length && text[i + 1] == '"')
                    {
                        i++;
                        continue;
                    }

                    inQuotes = !inQuotes;
                }
            }

            return !inQuotes;
        }

        private static string[] SplitCsvLine(string line, char delimiter)
        {
            var fields = new List<string>();
            var field = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (c == '"')
                {
                    // Escaped quote
                    if (inQuotes && i + 1 < line.Length && line[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = !inQuotes;
                    }
                }
                else if (c == delimiter && !inQuotes)
                {
                    fields.Add(field.ToString());
                    field.Clear();
                }
                else
                {
                    field.Append(c);
                }
            }

            fields.Add(field.ToString());
            return fields.ToArray();
        }


        public static string[] SplitLine(string line, char delimiter)
        {
            var cells = new List<string>(16);
            var cur = new System.Text.StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < line.Length; i++)
            {
                char c = line[i];

                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"')
                        {
                            cur.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        cur.Append(c);
                    }
                }
                else
                {
                    if (c == '"')
                    {
                        inQuotes = true;
                    }
                    else if (c == delimiter)
                    {
                        cells.Add(cur.ToString());
                        cur.Length = 0;
                    }
                    else
                    {
                        cur.Append(c);
                    }
                }
            }

            cells.Add(cur.ToString());
            return cells.ToArray();
        }
    }
}