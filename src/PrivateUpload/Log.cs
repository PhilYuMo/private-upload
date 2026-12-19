using System.IO;
using System.Text;

namespace PrivateUpload;

internal static class Log
{
    private static readonly object SyncRoot = new();

    private static string LogPath
    {
        get
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PrivateUpload");
            return Path.Combine(dir, "app.log");
        }
    }

    public static void Write(string message)
    {
        try
        {
            lock (SyncRoot)
            {
                string path = LogPath;
                Directory.CreateDirectory(Path.GetDirectoryName(path) ?? ".");
                File.AppendAllText(path, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + message + Environment.NewLine, Encoding.UTF8);
            }
        }
        catch
        {
        }
    }

    public static void Error(string context, Exception ex)
    {
        Write(context + ": " + ex);
    }
}
