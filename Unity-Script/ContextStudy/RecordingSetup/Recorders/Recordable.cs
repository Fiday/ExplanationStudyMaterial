using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using ContextStudy.RecordingSetup.Helpers;
using UnityEngine;

namespace ContextStudy.RecordingSetup.Recorders
{
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class CsvIgnoreAttribute : Attribute
    {
    }

    [AttributeUsage(AttributeTargets.Field)]
    public sealed class CsvNameAttribute : Attribute
    {
        public string Name { get; }

        public CsvNameAttribute(string name)
        {
            Name = name;
        }
    }

    [Serializable]
    public abstract class Recordable
    {
        public double timeStamp;

        private static readonly Dictionary<Type, FieldInfo[]> FieldCache = new();

        public static CsvHeader BuildHeader<T>() where T : Recordable
        {
            return BuildHeader(typeof(T));
        }

        public static CsvHeader BuildHeader(Type type)
        {
            var columns = new List<(string, char)>();

            foreach (var field in GetCachedFields(type))
            {
                string baseName = field.GetCustomAttribute<CsvNameAttribute>()?.Name ?? field.Name;
                AddFieldColumns(columns, field.FieldType, baseName);
            }

            return new CsvHeader(columns.ToArray());
        }

        public List<string> ToCsvRow(CultureInfo culture)
        {
            var values = new List<string>();

            foreach (var field in GetCachedFields(GetType()))
            {
                object value = field.GetValue(this);
                AddFieldValues(values, field.FieldType, value, culture);
            }

            return values;
        }

        public static T FromCsvRow<T>(string[] row, CsvHeader header, CultureInfo culture)
            where T : Recordable, new()
        {
            T instance = new T();

            foreach (var field in GetCachedFields(typeof(T)))
            {
                string baseName = field.GetCustomAttribute<CsvNameAttribute>()?.Name ?? field.Name;
                object parsed = ReadFieldValue(field.FieldType, baseName, row, header, culture);
                field.SetValue(instance, parsed);
            }

            return instance;
        }

        private static FieldInfo[] GetCachedFields(Type type)
        {
            if (!FieldCache.TryGetValue(type, out var fields))
            {
                fields = type
                    .GetFields(BindingFlags.Instance | BindingFlags.Public)
                    .Where(f => f.GetCustomAttribute<CsvIgnoreAttribute>() == null)
                    .OrderBy(f => f.MetadataToken)
                    .ToArray();

                FieldCache[type] = fields;
            }

            return fields;
        }

        private static void AddFieldColumns(List<(string, char)> columns, Type type, string baseName)
        {
            if (type == typeof(float))
            {
                columns.Add((baseName, 'F'));
            }
            else if (type == typeof(double))
            {
                columns.Add((baseName, 'D'));
            }
            else if (type == typeof(int))
            {
                columns.Add((baseName, 'I'));
            }
            else if (type == typeof(bool))
            {
                columns.Add((baseName, 'B'));
            }
            else if (type == typeof(string))
            {
                columns.Add((baseName, 'S'));
            }
            else if (type == typeof(Vector2))
            {
                columns.Add(($"{baseName}_x", 'F'));
                columns.Add(($"{baseName}_y", 'F'));
            }
            else if (type == typeof(Vector3))
            {
                columns.Add(($"{baseName}_x", 'F'));
                columns.Add(($"{baseName}_y", 'F'));
                columns.Add(($"{baseName}_z", 'F'));
            }
            else if (type == typeof(Vector4))
            {
                columns.Add(($"{baseName}_x", 'F'));
                columns.Add(($"{baseName}_y", 'F'));
                columns.Add(($"{baseName}_z", 'F'));
                columns.Add(($"{baseName}_w", 'F'));
            }
            else if (type == typeof(Quaternion))
            {
                columns.Add(($"{baseName}_x", 'F'));
                columns.Add(($"{baseName}_y", 'F'));
                columns.Add(($"{baseName}_z", 'F'));
                columns.Add(($"{baseName}_w", 'F'));
            }
            else
            {
                throw new NotSupportedException($"Unsupported CSV field type: {type.Name}");
            }
        }

        private static void AddFieldValues(List<string> values, Type type, object value, CultureInfo culture)
        {
            if (type == typeof(float))
            {
                values.Add(((float)value).ToString(culture));
            }
            else if (type == typeof(double))
            {
                values.Add(((double)value).ToString(culture));
            }
            else if (type == typeof(int))
            {
                values.Add(((int)value).ToString(culture));
            }
            else if (type == typeof(bool))
            {
                values.Add((bool)value ? "1" : "0");
            }
            else if (type == typeof(string))
            {
                values.Add((string)value ?? "");
            }
            else if (type == typeof(Vector2))
            {
                var v = (Vector2)value;
                values.Add(v.x.ToString(culture));
                values.Add(v.y.ToString(culture));
            }
            else if (type == typeof(Vector3))
            {
                var v = (Vector3)value;
                values.Add(v.x.ToString(culture));
                values.Add(v.y.ToString(culture));
                values.Add(v.z.ToString(culture));
            }
            else if (type == typeof(Vector4))
            {
                var v = (Vector4)value;
                values.Add(v.x.ToString(culture));
                values.Add(v.y.ToString(culture));
                values.Add(v.z.ToString(culture));
                values.Add(v.w.ToString(culture));
            }
            else if (type == typeof(Quaternion))
            {
                var q = (Quaternion)value;
                values.Add(q.x.ToString(culture));
                values.Add(q.y.ToString(culture));
                values.Add(q.z.ToString(culture));
                values.Add(q.w.ToString(culture));
            }
            else
            {
                throw new NotSupportedException($"Unsupported CSV field type: {type.Name}");
            }
        }

        private static object ReadFieldValue(Type type, string baseName, string[] row, CsvHeader header, CultureInfo culture)
        {
            string Cell(string name)
            {
                if (header != null && header.TryGet(name, out (int, char) idx))
                {
                    int i = idx.Item1;
                    if (i >= 0 && i < row.Length) return row[i];
                }

                return "";
            }

            if (type == typeof(float))
            {
                float.TryParse(Cell(baseName), NumberStyles.Float, culture, out var v);
                return v;
            }

            if (type == typeof(double))
            {
                double.TryParse(Cell(baseName), NumberStyles.Float, culture, out var v);
                return v;
            }

            if (type == typeof(int))
            {
                int.TryParse(Cell(baseName), NumberStyles.Integer, culture, out var v);
                return v;
            }

            if (type == typeof(bool))
            {
                string s = Cell(baseName);
                return s == "1" || (bool.TryParse(s, out var b) && b);
            }

            if (type == typeof(string))
            {
                return Cell(baseName);
            }

            if (type == typeof(Vector2))
            {
                float.TryParse(Cell($"{baseName}_x"), NumberStyles.Float, culture, out var x);
                float.TryParse(Cell($"{baseName}_y"), NumberStyles.Float, culture, out var y);
                return new Vector2(x, y);
            }

            if (type == typeof(Vector3))
            {
                float.TryParse(Cell($"{baseName}_x"), NumberStyles.Float, culture, out var x);
                float.TryParse(Cell($"{baseName}_y"), NumberStyles.Float, culture, out var y);
                float.TryParse(Cell($"{baseName}_z"), NumberStyles.Float, culture, out var z);
                return new Vector3(x, y, z);
            }

            if (type == typeof(Vector4))
            {
                float.TryParse(Cell($"{baseName}_x"), NumberStyles.Float, culture, out var x);
                float.TryParse(Cell($"{baseName}_y"), NumberStyles.Float, culture, out var y);
                float.TryParse(Cell($"{baseName}_z"), NumberStyles.Float, culture, out var z);
                float.TryParse(Cell($"{baseName}_w"), NumberStyles.Float, culture, out var w);
                return new Vector4(x, y, z, w);
            }

            if (type == typeof(Quaternion))
            {
                float.TryParse(Cell($"{baseName}_x"), NumberStyles.Float, culture, out var x);
                float.TryParse(Cell($"{baseName}_y"), NumberStyles.Float, culture, out var y);
                float.TryParse(Cell($"{baseName}_z"), NumberStyles.Float, culture, out var z);
                float.TryParse(Cell($"{baseName}_w"), NumberStyles.Float, culture, out var w);
                return new Quaternion(x, y, z, w);
            }

            throw new NotSupportedException($"Unsupported CSV field type: {type.Name}");
        }
    }
}