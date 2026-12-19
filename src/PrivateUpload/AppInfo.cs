using System;
using System.IO;

namespace PrivateUpload;

internal static class AppInfo
{
    public const string AppName = "私密上传";
    public const string MutexName = @"Local\PrivateUpload.SingleInstance";
    public const string ShowEventName = @"Local\PrivateUpload.ShowWindow";
    public const string RunValueName = "PrivateUpload";
    public const string FirewallRuleName = "PrivateUpload-LocalSubnet";
    public const string ConfigFileName = "PrivateUpload.config.json";
    public const string Version = "1.2.0";

    public static string ExePath => Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "PrivateUpload.exe");

    public static string DefaultDestination()
    {
        try
        {
            if (Directory.Exists("D:\\")) return "D:\\Private Share";
        }
        catch
        {
        }
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Private Share");
    }
}
