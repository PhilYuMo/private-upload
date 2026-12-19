using System;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace PrivateUpload;

internal sealed class AppConfig
{
    public string Destination { get; set; } = "";
    public int Port { get; set; }
    public string Token { get; set; } = "";
    public string Password { get; set; } = "";
    public string SessionSalt { get; set; } = "";
    public bool AutoStart { get; set; } = true;
    public string PreferIp { get; set; } = "";
    public bool FirstRunCompleted { get; set; }

    public static AppConfig CreateDefault() => new()
    {
        Destination = AppInfo.DefaultDestination(),
        Port = 0,
        AutoStart = true,
        FirstRunCompleted = false,
    };

    public static void Normalize(AppConfig config)
    {
        if (config == null) return;
        if (string.IsNullOrWhiteSpace(config.Destination)) config.Destination = AppInfo.DefaultDestination();
        if (config.Port < 0 || config.Port > 65535) config.Port = 0;
        config.Token ??= "";
        config.Password ??= "";
        config.SessionSalt ??= "";
        config.PreferIp ??= "";
    }
}

internal sealed class ConfigStore
{
    public string FilePath { get; }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public ConfigStore(string filePath)
    {
        FilePath = filePath;
    }

    public static string ResolveConfigPath()
    {
        string exeDir = Path.GetDirectoryName(AppInfo.ExePath) ?? AppContext.BaseDirectory;
        string exeConfig = Path.Combine(exeDir, AppInfo.ConfigFileName);
        string appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PrivateUpload");
        string appDataConfig = Path.Combine(appDataDir, "config.json");

        if (File.Exists(exeConfig)) return exeConfig;
        if (File.Exists(appDataConfig)) return appDataConfig;
        if (CanWriteDirectory(exeDir)) return exeConfig;

        try { Directory.CreateDirectory(appDataDir); } catch { }
        return appDataConfig;
    }

    public AppConfig Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return null;
            string text = File.ReadAllText(FilePath, Encoding.UTF8);
            var config = JsonSerializer.Deserialize<AppConfig>(text, JsonOptions);
            if (config != null) AppConfig.Normalize(config);
            return config;
        }
        catch
        {
            return null;
        }
    }

    public void Save(AppConfig config)
    {
        string dir = Path.GetDirectoryName(FilePath) ?? ".";
        Directory.CreateDirectory(dir);
        string tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(config, JsonOptions), new UTF8Encoding(false));
        File.Move(tmp, FilePath, true);
    }

    private static bool CanWriteDirectory(string dir)
    {
        try
        {
            string probe = Path.Combine(dir, ".pu-" + Guid.NewGuid().ToString("N") + ".tmp");
            using (new FileStream(probe, FileMode.CreateNew, FileAccess.Write, FileShare.None)) { }
            File.Delete(probe);
            return true;
        }
        catch
        {
            return false;
        }
    }
}
