using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace PrivateUpload;

internal sealed class TextMessage
{
    public string Content { get; init; } = "";
    public string SavedPath { get; init; } = "";
    public string SavedName { get; init; } = "";
    public DateTime ReceivedAt { get; init; }
}

internal static class TextInbox
{
    public const string FolderName = "文字消息";
    public const int MaxTextLength = 10000;
    public const int RecentLimit = 50;
    private static readonly UTF8Encoding Utf8WithBom = new(true);

    public static string Folder(string destination)
    {
        return Path.Combine(destination ?? "", FolderName);
    }

    public static TextMessage Save(string destination, string content)
    {
        string folder = Folder(destination);
        Directory.CreateDirectory(folder);
        DateTime now = DateTime.Now;
        string baseName = "文字-" + now.ToString("yyyyMMdd-HHmmss");
        string tempPath = Path.Combine(folder, ".text-" + Guid.NewGuid().ToString("N") + ".part");
        try
        {
            File.WriteAllText(tempPath, content, Utf8WithBom);
            string savedName = FileNameUtil.MoveUnique(tempPath, folder, baseName + ".txt");
            return new TextMessage
            {
                Content = content,
                SavedName = savedName,
                SavedPath = Path.Combine(folder, savedName),
                ReceivedAt = now,
            };
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            throw;
        }
    }

    public static List<TextMessage> LoadRecent(string destination, int max = RecentLimit)
    {
        var list = new List<TextMessage>();
        try
        {
            string folder = Folder(destination);
            if (!Directory.Exists(folder)) return list;
            IEnumerable<FileInfo> files = new DirectoryInfo(folder)
                .GetFiles("文字-*.txt", SearchOption.TopDirectoryOnly)
                .OrderByDescending(f => f.LastWriteTimeUtc)
                .ThenByDescending(f => f.Name, StringComparer.Ordinal)
                .Take(Math.Max(1, max));
            foreach (FileInfo file in files)
            {
                try
                {
                    if (file.Length > 2 * 1024 * 1024) continue;
                    string content = File.ReadAllText(file.FullName, Encoding.UTF8);
                    list.Add(new TextMessage
                    {
                        Content = content,
                        SavedName = file.Name,
                        SavedPath = file.FullName,
                        ReceivedAt = file.LastWriteTime,
                    });
                }
                catch
                {
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error("load text inbox", ex);
        }
        return list;
    }
}
