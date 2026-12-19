using System.IO;
using System.Windows.Forms;

namespace PrivateUpload;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // 提权助手：仅配置防火墙后退出，不初始化任何界面
        if (args.Length >= 2 && string.Equals(args[0], "--apply-firewall", StringComparison.OrdinalIgnoreCase))
        {
            return int.TryParse(args[1], out int helperPort) &&
                   helperPort >= 1 && helperPort <= 65535 &&
                   FirewallHelper.Apply(helperPort)
                ? 0
                : 1;
        }

        bool minimized = args.Any(a => string.Equals(a, "--minimized", StringComparison.OrdinalIgnoreCase));

        using var mutex = new Mutex(true, AppInfo.MutexName, out bool createdNew);
        if (!createdNew)
        {
            if (!minimized)
            {
                try
                {
                    using var showEvent = EventWaitHandle.OpenExisting(AppInfo.ShowEventName);
                    showEvent.Set();
                }
                catch
                {
                }
            }
            return 0;
        }

        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) =>
        {
            Log.Error("ui exception", e.Exception);
            MessageBox.Show("程序遇到错误：" + e.Exception.Message, AppInfo.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        };

        try
        {
            var store = new ConfigStore(ConfigStore.ResolveConfigPath());
            AppConfig config = store.Load();
            bool firstRun = config == null || !config.FirstRunCompleted;
            if (config == null) config = AppConfig.CreateDefault();
            else AppConfig.Normalize(config);

            bool destinationOk = DestinationUtil.EnsureDirectory(config.Destination, out string destinationError);
            if (firstRun || !destinationOk)
            {
                using var wizard = new WizardForm(config, firstRun, destinationError);
                if (wizard.ShowDialog() != DialogResult.OK) return 0;
                config.Destination = wizard.SelectedDestination;
                config.AutoStart = wizard.AutoStart;
                config.FirstRunCompleted = true;
            }

            CryptoUtil.EnsureCredentials(config);
            if (config.Port < 0 || config.Port > 65535) config.Port = 0;
            store.Save(config);
            AutoStartHelper.Set(config.AutoStart, AppInfo.ExePath);

            string sharedPath = Path.Combine(Path.GetDirectoryName(store.FilePath) ?? ".", "PrivateUpload.shared.json");
            var sharedStore = SharedFilesStore.Load(sharedPath);
            var server = new UploadServer(config, sharedStore);
            try
            {
                int boundPort = server.Start();
                if (config.Port != boundPort)
                {
                    config.Port = boundPort;
                    store.Save(config);
                }
            }
            catch (Exception ex)
            {
                Log.Error("start server", ex);
                MessageBox.Show("无法启动上传服务：" + ex.Message, AppInfo.AppName,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }

            var main = new MainForm(config, store, server, sharedStore, autoPromptFirewall: !minimized);
            using var context = new TrayContext(main);
            if (!minimized) context.ShowMain();
            Application.Run(context);
            try { server.Stop(); } catch { }
            return 0;
        }
        catch (Exception ex)
        {
            Log.Error("fatal", ex);
            MessageBox.Show("程序启动失败：" + ex.Message, AppInfo.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return 1;
        }
    }
}
