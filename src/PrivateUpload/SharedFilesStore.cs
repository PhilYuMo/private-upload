using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace PrivateUpload;

internal sealed class SharedFileEntry
{
    public string Id { get; set; } = "";
    public string Path { get; set; } = "";
    public string Name { get; set; } = "";
    public long Size { get; set; }
}

internal sealed class SharedFileInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public long Size { get; set; }
    public bool Available { get; set; }
}

internal sealed class SharedFilesStore
{
    public const int MaxEntries = 200;

    private readonly object _sync = new();
    private readonly string _filePath;
    private readonly List<SharedFileEntry> _entries = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    private SharedFilesStore(string filePath)
    {
        _filePath = filePath;
    }

    public string FilePath => _filePath;

    public static SharedFilesStore Load(string filePath)
    {
        var store = new SharedFilesStore(filePath);
        try
        {
            if (File.Exists(filePath))
            {
                string text = File.ReadAllText(filePath, Encoding.UTF8);
                List<SharedFileEntry> entries = JsonSerializer.Deserialize<List<SharedFileEntry>>(text, JsonOptions);
                if (entries != null)
                {
                    foreach (SharedFileEntry entry in entries)
                    {
                        if (entry == null || string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.Path)) continue;
                        if (string.IsNullOrEmpty(entry.Name)) entry.Name = Path.GetFileName(entry.Path);
                        store._entries.Add(entry);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("load shared files", ex);
        }
        return store;
    }

    public List<SharedFileInfo> Snapshot()
    {
        lock (_sync)
        {
            var list = new List<SharedFileInfo>(_entries.Count);
            foreach (SharedFileEntry entry in _entries)
            {
                bool available = false;
                long size = 0;
                try
                {
                    var info = new FileInfo(entry.Path);
                    if (info.Exists)
                    {
                        available = true;
                        size = info.Length;
                    }
                }
                catch
                {
                }
                list.Add(new SharedFileInfo
                {
                    Id = entry.Id,
                    Name = entry.Name,
                    Size = available ? size : 0,
                    Available = available,
                });
            }
            return list;
        }
    }

    public (bool Ok, string Error) Add(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return (false, "未选择文件。");
        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(path);
        }
        catch (Exception ex)
        {
            return (false, "路径无效：" + ex.Message);
        }
        if (!File.Exists(fullPath)) return (false, "文件不存在。");
        string name = Path.GetFileName(fullPath);
        lock (_sync)
        {
            foreach (SharedFileEntry existing in _entries)
            {
                if (string.Equals(existing.Path, fullPath, StringComparison.OrdinalIgnoreCase))
                    return (false, "该文件已在发送列表中。");
            }
            if (_entries.Count >= MaxEntries) return (false, "发送列表最多 " + MaxEntries + " 个文件。");
            long size;
            try
            {
                size = new FileInfo(fullPath).Length;
            }
            catch (Exception ex)
            {
                return (false, "无法读取文件：" + ex.Message);
            }
            var entry = new SharedFileEntry
            {
                Id = Guid.NewGuid().ToString("N")[..16],
                Path = fullPath,
                Name = name,
                Size = size,
            };
            _entries.Add(entry);
            try
            {
                SaveLocked();
            }
            catch (Exception ex)
            {
                _entries.Remove(entry);
                Log.Error("save shared files", ex);
                return (false, "保存发送列表失败：" + ex.Message);
            }
        }
        return (true, "");
    }

    public bool Remove(string id)
    {
        lock (_sync)
        {
            int removed = _entries.RemoveAll(e => string.Equals(e.Id, id, StringComparison.Ordinal));
            if (removed == 0) return false;
            try
            {
                SaveLocked();
            }
            catch (Exception ex)
            {
                Log.Error("save shared files", ex);
            }
            return true;
        }
    }

    public void Clear()
    {
        lock (_sync)
        {
            if (_entries.Count == 0) return;
            _entries.Clear();
            try
            {
                SaveLocked();
            }
            catch (Exception ex)
            {
                Log.Error("save shared files", ex);
            }
        }
    }

    public bool TryGetDownload(string id, out string fullPath, out string name, out long size)
    {
        fullPath = null;
        name = null;
        size = 0;
        if (string.IsNullOrEmpty(id)) return false;
        lock (_sync)
        {
            SharedFileEntry entry = _entries.FirstOrDefault(e => string.Equals(e.Id, id, StringComparison.Ordinal));
            if (entry == null) return false;
            try
            {
                var info = new FileInfo(entry.Path);
                if (!info.Exists) return false;
                fullPath = entry.Path;
                name = entry.Name;
                size = info.Length;
                return true;
            }
            catch
            {
                return false;
            }
        }
    }

    private void SaveLocked()
    {
        string dir = Path.GetDirectoryName(_filePath) ?? ".";
        Directory.CreateDirectory(dir);
        string tmp = _filePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(_entries, JsonOptions), new UTF8Encoding(false));
        File.Move(tmp, _filePath, true);
    }
}
