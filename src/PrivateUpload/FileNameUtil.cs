using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace PrivateUpload;

internal static class FileNameUtil
{
    private static readonly Regex ReservedPattern = new(
        @"^(CON|PRN|AUX|NUL|COM[1-9]|LPT[1-9])$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string Sanitize(string input)
    {
        string name = input ?? "";
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
        {
            if (c >= 0x20 && c != 0x7f) sb.Append(c);
        }
        name = sb.ToString();

        int slash = name.LastIndexOfAny(new[] { '/', '\\' });
        if (slash >= 0) name = name[(slash + 1)..];

        foreach (char c in "<>:\"|?*") name = name.Replace(c, '_');
        name = name.TrimEnd('.', ' ');
        name = name.Trim();

        if (name.Length == 0 || name == "." || name == "..") name = "未命名文件";

        int dot = name.IndexOf('.');
        string stem = dot > 0 ? name[..dot] : name;
        if (ReservedPattern.IsMatch(stem)) name = "_" + name;

        return Truncate(name);
    }

    public static string Truncate(string name, int max = 170)
    {
        if (name.Length <= max) return name;
        string ext = Path.GetExtension(name);
        string baseName = ext.Length > 0 && name.Length > ext.Length ? name[..^ext.Length] : name;
        string keepExt = ext.Length <= 40 ? ext : "";
        int baseMax = Math.Max(1, max - keepExt.Length);
        if (baseName.Length > baseMax) baseName = baseName[..baseMax];
        return baseName + keepExt;
    }

    public static string MoveUnique(string tempPath, string directory, string name)
    {
        string ext = Path.GetExtension(name);
        string baseName = ext.Length > 0 && name.Length > ext.Length ? name[..^ext.Length] : name;
        for (int i = 0; i < 100000; i++)
        {
            string candidate = i == 0 ? name : baseName + " (" + i + ")" + ext;
            string fullPath = Path.Combine(directory, candidate);
            try
            {
                File.Move(tempPath, fullPath);
                return candidate;
            }
            catch (IOException) when (File.Exists(fullPath))
            {
            }
        }
        throw new IOException("无法生成唯一文件名");
    }
}
