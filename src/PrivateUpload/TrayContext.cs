using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PrivateUpload;

internal sealed class TrayContext : ApplicationContext
{
    private readonly MainForm _main;
    private readonly NotifyIcon _tray;
    private readonly Icon _trayIcon;
    private readonly ContextMenuStrip _menu;
    private readonly System.Windows.Forms.Timer _timer;
    private readonly EventWaitHandle _showEvent;
    private bool _exiting;
    private bool _balloonShown;

    public TrayContext(MainForm main)
    {
        _main = main;
        _trayIcon = ResourceLoader.LoadAppIcon(16, 16);
        _menu = BuildMenu();
        _tray = new NotifyIcon
        {
            Icon = _trayIcon,
            ContextMenuStrip = _menu,
            Text = AppInfo.AppName,
            Visible = true,
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) ShowMain();
        };
        _tray.DoubleClick += (_, _) => ShowMain();

        _main.StateChanged += (_, _) => UpdateTrayText();
        _main.HiddenToTray += (_, _) =>
        {
            if (_balloonShown) return;
            _balloonShown = true;
            try
            {
                _tray.ShowBalloonTip(2500, AppInfo.AppName, "已最小化到托盘，上传服务继续运行。", ToolTipIcon.Info);
            }
            catch
            {
            }
        };
        _main.ExitRequested += (_, _) => ExitApp();

        _showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, AppInfo.ShowEventName);
        _timer = new System.Windows.Forms.Timer { Interval = 300 };
        _timer.Tick += (_, _) =>
        {
            try
            {
                if (_showEvent.WaitOne(0)) ShowMain();
            }
            catch
            {
            }
        };
        _timer.Start();
        UpdateTrayText();
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip();
        var open = new ToolStripMenuItem("打开控制台");
        open.Font = new Font(open.Font, FontStyle.Bold);
        open.Click += (_, _) => ShowMain();
        var copy = new ToolStripMenuItem("复制访问地址");
        copy.Click += (_, _) => CopyUrl();
        var dir = new ToolStripMenuItem("打开保存目录");
        dir.Click += (_, _) => OpenDestination();
        var exit = new ToolStripMenuItem("退出程序");
        exit.Click += (_, _) => ExitApp();
        menu.Items.Add(open);
        menu.Items.Add(copy);
        menu.Items.Add(dir);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(exit);
        return menu;
    }

    public void ShowMain()
    {
        if (_exiting) return;
        try
        {
            _main.ShowFromTray();
        }
        catch (Exception ex)
        {
            Log.Error("show main", ex);
        }
    }

    private void CopyUrl()
    {
        string url = _main.CurrentUrl;
        if (string.IsNullOrEmpty(url))
        {
            try { _tray.ShowBalloonTip(2000, AppInfo.AppName, "当前没有可复制的访问地址。", ToolTipIcon.Warning); } catch { }
            return;
        }
        try
        {
            Clipboard.SetText(url);
            _tray.ShowBalloonTip(1500, AppInfo.AppName, "已复制访问地址。", ToolTipIcon.Info);
        }
        catch
        {
        }
    }

    private void OpenDestination()
    {
        try
        {
            string dest = _main.Config.Destination;
            if (!Directory.Exists(dest)) Directory.CreateDirectory(dest);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "\"" + dest + "\"",
                UseShellExecute = true,
            });
        }
        catch
        {
        }
    }

    private void UpdateTrayText()
    {
        try
        {
            _tray.Text = AppInfo.AppName + (_main.Server.IsRunning ? " · 运行中" : " · 已停止");
        }
        catch
        {
        }
    }

    private void ExitApp()
    {
        if (_exiting) return;
        _exiting = true;
        try { _timer.Stop(); _timer.Dispose(); } catch { }
        try { _main.Server.Stop(); } catch { }
        try { _tray.Visible = false; _tray.Dispose(); } catch { }
        try { _main.CloseForExit(); } catch { }
        try { _main.Dispose(); } catch { }
        try { _menu.Dispose(); } catch { }
        try { _trayIcon.Dispose(); } catch { }
        try { _showEvent.Dispose(); } catch { }
        ExitThread();
    }
}
