using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class DictionaryBinarySerializer
{
    public static (int, string) Save(string path, Dictionary<Guid, List<Vector3>> dict)
    {
        try
        {
            if (!Directory.Exists(Path.Combine(Application.streamingAssetsPath, "wallfiles")))
            {
                Directory.CreateDirectory(Path.Combine(Application.streamingAssetsPath, "wallfiles"));
            }

            path = "wallfiles\\" + path;
            
            string fullPath = Path.Combine(Application.streamingAssetsPath, path);
            
            
            // if files exist in directory get last one that was created and increment appendet number
            
            DirectoryInfo dirInfo = new DirectoryInfo(Path.Combine(Application.streamingAssetsPath, "wallfiles"));
            FileInfo[] files = dirInfo.GetFiles("*.dat");
            int maxNumber = 0;
            foreach (var file in files)
            {
                string fileNameWithoutExtension = Path.GetFileNameWithoutExtension(file.Name);
                string[] parts = fileNameWithoutExtension.Split('_');
                if (parts.Length > 1 && int.TryParse(parts[^1], out int number))
                {
                    maxNumber = Math.Max(maxNumber, number);
                }
                
            }
            
            fullPath = Path.Combine(Application.streamingAssetsPath, "wallfiles", $"{Path.GetFileNameWithoutExtension(path)}_{maxNumber + 1}.dat");
            
            using var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write);
            using var writer = new BinaryWriter(fs);
            
            writer.Write(dict.Count);
            foreach (var kv in dict)
            {
                writer.Write(kv.Key.ToString());
                writer.Write(ListVector3ToString(kv.Value));
                
            }

            Debug.Log("Saved dictionary to " + path);
            // Show in info Text

            return (0, "Saved dictionary to " + path);
        }
        catch (Exception e)
        {
            Debug.LogError("Error saving dictionary: " + e.Message);
            return (1, "Error saving dictionary: " + e.Message);
        }
    }

    public static (int, string) Save(string path,
        Dictionary<Guid, (List<Vector3>, bool exclude, bool consideredWall)> wallObjects)
    {
        try
        {
            if (!Directory.Exists(Path.Combine(Application.streamingAssetsPath, "wallfiles")))
            {
                Directory.CreateDirectory(Path.Combine(Application.streamingAssetsPath, "wallfiles"));
            }

            path = "wallfiles\\" + path;
            
            string fullPath = Path.Combine(Application.streamingAssetsPath, path);
            
            using var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write);
            using var writer = new BinaryWriter(fs);

            writer.Write(wallObjects.Count);
            foreach (var kv in wallObjects)
            {
                writer.Write(kv.Key.ToString());
                writer.Write(
                    
                    ListVector3ToString(kv.Value.Item1));
                writer.Write(kv.Value.exclude);
                writer.Write(kv.Value.consideredWall);
            }

            Debug.Log("Saved dictionary to " + path);
            // Show in info Text

            return (0, "Saved dictionary to " + path);
        }
        catch (Exception e)
        {
            Debug.LogError("Error saving dictionary: " + e.Message);
            return (1, "Error saving dictionary: " + e.Message);
        }
        
    }
 
    
    
    private static string ListVector3ToString(List<Vector3> list)
    {
        return string.Join(";", list.ConvertAll(v => $"{v.x},{v.y},{v.z}"));
    }

    private static List<Vector3> StringToListVector3(string str)
    {
        var list = new List<Vector3>();
        var vectorStrings = str.Split(';');
        foreach (var vectorString in vectorStrings)
        {
            var components = vectorString.Split(',');
            if (components.Length == 3 &&
                float.TryParse(components[0], out float x) &&
                float.TryParse(components[1], out float y) &&
                float.TryParse(components[2], out float z))
            {
                list.Add(new Vector3(x, y, z));
            }
        }

        return list;
    }

    
    public static Dictionary<Guid, (List<Vector3>, bool exclude, bool consideredWall)> LoadWithFlags(string path)
    {
        var dict = new Dictionary<Guid, (List<Vector3>, bool exclude, bool consideredWall)>();

        // Combine with StreamingAssets path
        
        if (!Directory.Exists(Path.Combine(Application.streamingAssetsPath, "wallfiles")))
        {
            Directory.CreateDirectory(Path.Combine(Application.streamingAssetsPath, "wallfiles"));
        }

        //path = "wallfiles\\" + path;
        
        path = Path.Combine(Application.streamingAssetsPath, path);
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);
        using var reader = new BinaryReader(fs);

        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            Guid key = Guid.Parse(reader.ReadString());
            List<Vector3> value = new List<Vector3>();

            string valueString = reader.ReadString();

            value = StringToListVector3(valueString);
            bool exclude = reader.ReadBoolean();
            bool consideredWall = reader.ReadBoolean();
            dict[key] = (value, exclude, consideredWall);
        }

        return dict;
    }

    public static Dictionary<Guid, List<Vector3>> Load(string path)
    {
        var dict = new Dictionary<Guid, List<Vector3>>();

        // Combine with StreamingAssets path
        
        if (!Directory.Exists(Path.Combine(Application.streamingAssetsPath, "wallfiles")))
        {
            Directory.CreateDirectory(Path.Combine(Application.streamingAssetsPath, "wallfiles"));
        }

        //path = "wallfiles\\" + path;
        
        path = Path.Combine(Application.streamingAssetsPath, path);
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);
        using var reader = new BinaryReader(fs);

        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            Guid key = Guid.Parse(reader.ReadString());
            List<Vector3> value = new List<Vector3>();

            string valueString = reader.ReadString();

            value = StringToListVector3(valueString);
            dict[key] = value;
        }

        return dict;
    }

    public static void SaveCeiling(string path, Dictionary<Guid, List<(Guid wallId, int cornerIndex)>> dict)
    {
        string fullPath = Path.Combine(Application.streamingAssetsPath, path);
        using var fs = new FileStream(fullPath, FileMode.Create, FileAccess.Write);
        using var writer = new BinaryWriter(fs);

        writer.Write(dict.Count);
        foreach (var kv in dict)
        {
            writer.Write(kv.Key.ToString());
            writer.Write(ListWallCornerToString(kv.Value));
        }

        Debug.Log("Saved ceiling dictionary to " + path);
    }

    private static string ListWallCornerToString(List<(Guid wallId, int cornerIndex)> kvValue)
    {
        return string.Join(";", kvValue.ConvertAll(v => $"{v.wallId},{v.cornerIndex}"));
    }

    public static Dictionary<Guid, List<(Guid wallId, int cornerIndex)>> LoadCeiling(string path)
    {
        var dict = new Dictionary<Guid, List<(Guid wallId, int cornerIndex)>>();

        // Combine with StreamingAssets path
        path = Path.Combine(Application.streamingAssetsPath, path);
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read);
        using var reader = new BinaryReader(fs);

        int count = reader.ReadInt32();
        for (int i = 0; i < count; i++)
        {
            Guid key = Guid.Parse(reader.ReadString());
            List<(Guid wallId, int cornerIndex)> value = new List<(Guid wallId, int cornerIndex)>();

            string valueString = reader.ReadString();
            var entries = valueString.Split(';');
            foreach (var entry in entries)
            {
                var parts = entry.Split(',');
                if (parts.Length == 2)
                {
                    Guid wallId = Guid.Parse(parts[0]);
                    int cornerIndex = int.Parse(parts[1]);
                    value.Add((wallId, cornerIndex));
                }
            }

            dict[key] = value;
        }

        return dict;
    }
}