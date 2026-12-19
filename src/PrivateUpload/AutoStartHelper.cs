using System;
using Microsoft.Win32;

namespace PrivateUpload;

internal static class AutoStartHelper
{
    private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public static void Set(bool enabled, string exePath)
    {
        try
        {
            using RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKeyPath, true);
            if (key == null) return;
            if (enabled)
            {
                key.SetValue(AppInfo.RunValueName, "\"" + exePath + "\" --minimized", RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue(AppInfo.RunValueName, false);
            }
        }
        catch
        {
        }
    }
}
