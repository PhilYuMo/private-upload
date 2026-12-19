using System;
using System.IO;

namespace PrivateUpload;

internal static class DestinationUtil
{
    public static bool EnsureDirectory(string path, out string error)
    {
        error = "";
        try
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                error = "保存目录不能为空";
                return false;
            }
            Directory.CreateDirectory(path);
            string probe = Path.Combine(path, ".pu-write-test-" + Guid.NewGuid().ToString("N") + ".tmp");
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            File.Delete(probe);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
