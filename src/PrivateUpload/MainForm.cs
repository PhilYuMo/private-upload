using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Net.NetworkInformation;
using System.Windows.Forms;

namespace PrivateUpload;

internal sealed class MainForm : Form
{
    private readonly AppConfig _config;
    private readonly ConfigStore _store;
    private readonly UploadServer _server;
    private readonly SharedFilesStore _sharedStore;
    private readonly bool _autoPromptFirewall;

    private Label _lblSubtitle;
    private Label _lblTopStatus;
    private Label _lblDetail;
    private Label _lblFirewall;
    private Label _lblFooter;
    private Label _lblQrCaption;
    private TextBox _txtUrl;
    private TextBox _txtPassword;
    private CheckBox _chkShow;
    private PictureBox _picQr;
    private Button _btnStart;
    private Button _btnStop;
    private Button _btnRestart;
    private Button _btnOpenDir;
    private Button _btnSettings;
    private Button _btnFirewall;
    private Button _btnRefresh;
    private Button _btnRegenerate;
    private Button _btnAutoStart;
    private Button _btnExit;
    private Button _btnOpenLocal;
    private Button _btnHelp;
    private Button _btnChangePassword;
    private Button _btnShare;

    private Bitmap _qrBitmap;
    private string _lastQrUrl;
    private bool _busy;
    private bool _firewallBusy;
    private bool _allowClose;
    private bool _shownOnce;
    private bool? _firewallConfigured;

    public event EventHandler StateChanged;
    public event EventHandler HiddenToTray;
    public event EventHandler ExitRequested;

    public string CurrentUrl { get; private set; }
    public AppConfig Config => _config;
    public UploadServer Server => _server;

    public MainForm(AppConfig config, ConfigStore store, UploadServer server, SharedFilesStore sharedStore, bool autoPromptFirewall)
    {
        _config = config;
        _store = store;
        _server = server;
        _sharedStore = sharedStore;
        _autoPromptFirewall = autoPromptFirewall;

        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = AppInfo.AppName;
        ClientSize = new Size(840, 612);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        ShowInTaskbar = true;
        BackColor = UiTheme.Canvas;
        Font = UiTheme.Font(9.5f);
        DoubleBuffered = true;
        Icon = ResourceLoader.LoadAppIcon(32, 32);

        BuildUi();

        _btnStart.Click += async (_, _) => await StartServiceAsync(true);
        _btnStop.Click += (_, _) => StopService();
        _btnRestart.Click += async (_, _) => await RestartServiceAsync();
        _btnOpenDir.Click += (_, _) => OpenDestination();
        _btnSettings.Click += (_, _) => OpenSettings();
        _btnFirewall.Click += async (_, _) => await ApplyFirewallFromButtonAsync();
        _btnRefresh.Click += async (_, _) => await RefreshFromButtonAsync();
        _btnRegenerate.Click += (_, _) => RegenerateCredentials();
        _btnAutoStart.Click += (_, _) => ToggleAutoStart();
        _btnExit.Click += (_, _) => RequestExit();
        _btnOpenLocal.Click += (_, _) => OpenLocalPage();
        _btnHelp.Click += (_, _) => ShowHelp();
        _btnChangePassword.Click += (_, _) => OpenChangePassword();
        _btnShare.Click += (_, _) => OpenShare();
        _btnCopyUrl.Click += (_, _) => CopyToClipboard(CurrentUrl, "访问地址");
        _btnCopyPassword.Click += (_, _) => CopyToClipboard(_config.Password, "访问密码");
        _chkShow.CheckedChanged += (_, _) => _txtPassword.UseSystemPasswordChar = !_chkShow.Checked;

        NetworkChange.NetworkAddressChanged += OnNetworkAddressChanged;

        RefreshConfigUi();
    }

    private Button _btnCopyUrl;
    private Button _btnCopyPassword;

    private void BuildUi()
    {
        var title = new Label
        {
            Text = AppInfo.AppName,
            AutoSize = true,
            Font = UiTheme.Font(22, FontStyle.Bold),
            ForeColor = UiTheme.Text,
            BackColor = UiTheme.Canvas,
            Location = new Point(24, 12),
        };
        Controls.Add(title);

        _lblSubtitle = new Label
        {
            AutoSize = false,
            Size = new Size(660, 22),
            Location = new Point(24, 58),
            Font = UiTheme.Font(9f),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.Canvas,
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        Controls.Add(_lblSubtitle);

        _lblTopStatus = new Label
        {
            AutoSize = false,
            Size = new Size(190, 30),
            Location = new Point(626, 16),
            Font = UiTheme.Font(10.5f, FontStyle.Bold),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.Canvas,
            TextAlign = ContentAlignment.MiddleRight,
            Text = "● 检查中",
        };
        Controls.Add(_lblTopStatus);

        // ---------- 手机访问卡片 ----------
        var accessCard = new RoundedPanel
        {
            Location = new Point(20, 92),
            Size = new Size(520, 252),
        };
        Controls.Add(accessCard);

        accessCard.Controls.Add(MakeFixedLabel("访问地址", 20, 20, 74, 26, 9.5f, FontStyle.Regular, UiTheme.Muted, ContentAlignment.MiddleLeft, Color.White));
        _txtUrl = MakeTextBox(98, 17, 310, 30);
        _txtUrl.Font = UiTheme.Font(9f);
        accessCard.Controls.Add(_txtUrl);
        _btnCopyUrl = MakeCardButton("复制地址", 416, 17, 84, 30, false);
        accessCard.Controls.Add(_btnCopyUrl);

        accessCard.Controls.Add(MakeFixedLabel("访问密码", 20, 62, 74, 26, 9.5f, FontStyle.Regular, UiTheme.Muted, ContentAlignment.MiddleLeft, Color.White));
        _txtPassword = MakeTextBox(98, 59, 180, 30);
        _txtPassword.UseSystemPasswordChar = true;
        accessCard.Controls.Add(_txtPassword);
        _chkShow = new CheckBox
        {
            Text = "显示",
            AutoSize = false,
            Location = new Point(286, 61),
            Size = new Size(52, 26),
            BackColor = Color.White,
            ForeColor = UiTheme.Muted,
            Font = UiTheme.Font(9f),
            FlatStyle = FlatStyle.Standard,
        };
        accessCard.Controls.Add(_chkShow);
        _btnCopyPassword = MakeCardButton("复制密码", 344, 59, 100, 30, false);
        accessCard.Controls.Add(_btnCopyPassword);

        _btnOpenLocal = MakeCardButton("在电脑上打开", 98, 104, 132, 32, false);
        accessCard.Controls.Add(_btnOpenLocal);
        _btnHelp = MakeCardButton("使用说明", 242, 104, 100, 32, false);
        accessCard.Controls.Add(_btnHelp);
        _btnChangePassword = MakeCardButton("修改密码", 354, 104, 100, 32, false);
        accessCard.Controls.Add(_btnChangePassword);

        var note = MakeFixedLabel(
            "第一次打开需要输入密码，之后浏览器会记住登录状态。\r\n上传会保留原文件名、内容和修改时间；重名自动加 (1)。",
            20, 152, 480, 64, 8.5f, FontStyle.Regular, UiTheme.Muted, ContentAlignment.TopLeft, Color.White);
        accessCard.Controls.Add(note);

        // ---------- 二维码卡片 ----------
        var qrCard = new RoundedPanel
        {
            Location = new Point(552, 92),
            Size = new Size(268, 252),
        };
        Controls.Add(qrCard);

        _picQr = new PictureBox
        {
            Location = new Point(29, 18),
            Size = new Size(210, 210),
            BackColor = Color.White,
            SizeMode = PictureBoxSizeMode.CenterImage,
        };
        qrCard.Controls.Add(_picQr);

        _lblQrCaption = MakeFixedLabel("二维码加载中…", 12, 232, 244, 18, 8.5f, FontStyle.Regular, UiTheme.Muted, ContentAlignment.MiddleCenter, Color.White);
        qrCard.Controls.Add(_lblQrCaption);

        // ---------- 服务卡片 ----------
        var serviceCard = new RoundedPanel
        {
            Location = new Point(20, 358),
            Size = new Size(800, 176),
        };
        Controls.Add(serviceCard);

        _lblDetail = MakeFixedLabel("", 20, 18, 760, 24, 9.5f, FontStyle.Regular, UiTheme.Text, ContentAlignment.MiddleLeft, Color.White);
        _lblDetail.AutoEllipsis = true;
        serviceCard.Controls.Add(_lblDetail);

        _lblFirewall = MakeFixedLabel("防火墙：检查中…", 20, 44, 760, 20, 8.5f, FontStyle.Regular, UiTheme.Muted, ContentAlignment.MiddleLeft, Color.White);
        _lblFirewall.AutoEllipsis = true;
        serviceCard.Controls.Add(_lblFirewall);

        _btnStart = MakeCardButton("启动服务", 20, 74, 88, 32, true);
        serviceCard.Controls.Add(_btnStart);
        _btnStop = MakeCardButton("停止服务", 116, 74, 88, 32, false);
        serviceCard.Controls.Add(_btnStop);
        _btnRestart = MakeCardButton("重启服务", 212, 74, 88, 32, false);
        serviceCard.Controls.Add(_btnRestart);
        _btnOpenDir = MakeCardButton("打开保存目录", 320, 74, 124, 32, false);
        serviceCard.Controls.Add(_btnOpenDir);
        _btnSettings = MakeCardButton("设置", 456, 74, 76, 32, false);
        serviceCard.Controls.Add(_btnSettings);
        _btnFirewall = MakeCardButton("放行防火墙", 544, 74, 108, 32, false);
        serviceCard.Controls.Add(_btnFirewall);
        _btnRefresh = MakeCardButton("刷新地址", 660, 74, 92, 32, false);
        serviceCard.Controls.Add(_btnRefresh);

        _btnRegenerate = MakeCardButton("重新生成地址和密码", 20, 120, 190, 32, false);
        serviceCard.Controls.Add(_btnRegenerate);
        _btnAutoStart = MakeCardButton("登录自启：检查中", 222, 120, 240, 32, false);
        serviceCard.Controls.Add(_btnAutoStart);
        _btnShare = MakeCardButton("手机互传...", 472, 120, 170, 32, false);
        serviceCard.Controls.Add(_btnShare);
        _btnExit = MakeCardButton("退出程序", 660, 120, 92, 32, false);
        serviceCard.Controls.Add(_btnExit);

        _lblFooter = MakeFixedLabel(
            "关闭窗口会最小化到托盘，上传服务保持运行；右键托盘图标可退出。",
            24, 552, 792, 40, 8.5f, FontStyle.Regular, UiTheme.Muted, ContentAlignment.TopLeft, UiTheme.Canvas);
        Controls.Add(_lblFooter);
    }

    private Label MakeFixedLabel(string text, int x, int y, int w, int h, float fontSize,
        FontStyle style, Color color, ContentAlignment align, Color backColor)
    {
        return new Label
        {
            Text = text,
            AutoSize = false,
            Location = new Point(x, y),
            Size = new Size(w, h),
            Font = UiTheme.Font(fontSize, style),
            ForeColor = color,
            BackColor = backColor,
            TextAlign = align,
            AutoEllipsis = false,
        };
    }

    private TextBox MakeTextBox(int x, int y, int w, int h)
    {
        return new TextBox
        {
            Location = new Point(x, y),
            Size = new Size(w, h),
            ReadOnly = true,
            TabStop = false,
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            Font = UiTheme.Font(9.5f),
            AutoSize = false,
        };
    }

    private Button MakeCardButton(string text, int x, int y, int w, int h, bool primary)
    {
        Button button = UiTheme.MakeButton(text, primary);
        button.Location = new Point(x, y);
        button.Size = new Size(w, h);
        return button;
    }

    // ---------- 界面刷新 ----------

    public void RefreshConfigUi()
    {
        _lblSubtitle.Text = "手机扫码上传 · 自动保存到 " + _config.Destination;
        _txtPassword.Text = _config.Password;
        _txtPassword.SelectionStart = 0;
        _txtPassword.SelectionLength = 0;
        UpdateAddressUi();
        UpdateServiceUi();
    }

    public void UpdateAddressUi()
    {
        int port = GetActivePort();
        LanAddress address = NetworkUtil.SelectAddress(_config.PreferIp);
        if (address == null)
        {
            CurrentUrl = null;
            _txtUrl.Text = "未检测到局域网地址";
            _txtUrl.SelectionStart = 0;
            _txtUrl.SelectionLength = 0;
            _picQr.Image = null;
            _qrBitmap?.Dispose();
            _qrBitmap = null;
            _lastQrUrl = null;
            _lblQrCaption.Text = "未检测到局域网 IP";
            _lblQrCaption.ForeColor = UiTheme.Red;
            NotifyStateChanged();
            return;
        }

        string url = "http://" + address.IpAddress + ":" + port + "/" + _config.Token + "/";
        CurrentUrl = url;
        _txtUrl.Text = url;
        _txtUrl.SelectionStart = 0;
        _txtUrl.SelectionLength = 0;
        UpdateQr(url);
        NotifyStateChanged();
    }

    private void UpdateQr(string url)
    {
        if (url == _lastQrUrl && _qrBitmap != null)
        {
            return;
        }
        try
        {
            Bitmap bitmap = QrCodeUtil.Create(url, 210);
            _picQr.Image = null;
            _qrBitmap?.Dispose();
            _qrBitmap = bitmap;
            _picQr.Image = bitmap;
            _lastQrUrl = url;
            _lblQrCaption.Text = "手机扫码打开（仍需输入密码）";
            _lblQrCaption.ForeColor = UiTheme.Muted;
        }
        catch (Exception ex)
        {
            Log.Error("qr", ex);
            _picQr.Image = null;
            _qrBitmap?.Dispose();
            _qrBitmap = null;
            _lastQrUrl = null;
            _lblQrCaption.Text = "二维码生成失败";
            _lblQrCaption.ForeColor = UiTheme.Red;
        }
    }

    public void UpdateServiceUi()
    {
        bool running = _server.IsRunning;
        _lblTopStatus.Text = running ? "● 运行中" : "● 已停止";
        _lblTopStatus.ForeColor = running ? UiTheme.Green : UiTheme.Muted;

        if (running)
        {
            _lblDetail.Text = "服务运行中 · 端口 " + _server.Port + " · 保存到 " + _config.Destination;
            _lblDetail.ForeColor = UiTheme.Text;
        }
        else
        {
            _lblDetail.Text = "服务未运行 · 保存到 " + _config.Destination;
            _lblDetail.ForeColor = UiTheme.Muted;
        }

        _btnAutoStart.Text = _config.AutoStart
            ? "登录自启：已启用（点击关闭）"
            : "登录自启：已关闭（点击启用）";

        UpdateFirewallLabel();
        UpdateActionButtons();
        NotifyStateChanged();
    }

    private void UpdateFirewallLabel()
    {
        int port = GetActivePort();
        if (_firewallConfigured == null)
        {
            _lblFirewall.Text = "防火墙：检查中…";
            _lblFirewall.ForeColor = UiTheme.Muted;
        }
        else if (_firewallConfigured.Value)
        {
            _lblFirewall.Text = "防火墙：已放行（端口 " + port + "，仅本地子网）";
            _lblFirewall.ForeColor = UiTheme.Green;
        }
        else
        {
            _lblFirewall.Text = "防火墙：尚未放行（点“放行防火墙”）";
            _lblFirewall.ForeColor = UiTheme.Amber;
        }
    }

    private void UpdateActionButtons()
    {
        bool running = _server.IsRunning;
        _btnStart.Enabled = !_busy && !running;
        _btnStop.Enabled = !_busy && running;
        _btnRestart.Enabled = !_busy;
        _btnOpenDir.Enabled = !_busy;
        _btnSettings.Enabled = !_busy;
        _btnFirewall.Enabled = !_busy && !_firewallBusy;
        _btnRefresh.Enabled = !_busy;
        _btnRegenerate.Enabled = !_busy;
        _btnAutoStart.Enabled = !_busy;
        _btnOpenLocal.Enabled = !_busy;
        _btnHelp.Enabled = !_busy;
        _btnChangePassword.Enabled = !_busy;
        _btnShare.Enabled = !_busy;
        _btnExit.Enabled = !_busy;
    }

    private int GetActivePort()
    {
        if (_server.IsRunning) return _server.Port;
        return _config.Port > 0 ? _config.Port : 18080;
    }

    private void SetBusy(bool busy)
    {
        _busy = busy;
        UpdateActionButtons();
    }

    private void SetFooter(string text)
    {
        _lblFooter.Text = text;
    }

    private void NotifyStateChanged()
    {
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    // ---------- 防火墙 ----------

    private async Task RefreshFirewallAsync(bool promptIfMissing)
    {
        int port = GetActivePort();
        bool configured;
        try
        {
            configured = await Task.Run(() => FirewallHelper.IsRuleConfigured(port));
        }
        catch
        {
            configured = false;
        }
        _firewallConfigured = configured;
        UpdateFirewallLabel();
        if (!configured && promptIfMissing)
        {
            await ApplyFirewallAsync(false);
        }
    }

    private async Task<bool> ApplyFirewallAsync(bool userInitiated)
    {
        if (_firewallBusy) return false;
        _firewallBusy = true;
        UpdateActionButtons();
        int port = GetActivePort();
        try
        {
            SetFooter("正在等待管理员确认防火墙…");
            bool ok = await Task.Run(() => FirewallHelper.ApplyWithElevation(port));
            _firewallConfigured = ok;
            UpdateFirewallLabel();
            if (ok)
            {
                SetFooter("防火墙已放行（端口 " + port + "）。");
                NotifyStateChanged();
            }
            else
            {
                SetFooter("未放行防火墙（可能取消了管理员授权）；手机可能无法访问。");
                if (userInitiated)
                {
                    MessageBox.Show(this,
                        "未完成防火墙放行，可能取消了管理员授权。之后可以再点“放行防火墙”。",
                        AppInfo.AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            return ok;
        }
        catch (Exception ex)
        {
            Log.Error("firewall", ex);
            if (userInitiated)
            {
                MessageBox.Show(this, "放行防火墙失败：" + ex.Message, AppInfo.AppName,
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            return false;
        }
        finally
        {
            _firewallBusy = false;
            UpdateActionButtons();
        }
    }

    private async Task ApplyFirewallFromButtonAsync()
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            await ApplyFirewallAsync(true);
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ---------- 服务 ----------

    private async Task<bool> StartServiceAsync(bool promptFirewall)
    {
        if (_busy) return false;
        SetBusy(true);
        try
        {
            int port;
            try
            {
                port = _server.Start();
            }
            catch (Exception ex)
            {
                Log.Error("start service", ex);
                SetFooter("服务启动失败：" + ex.Message);
                MessageBox.Show(this, "服务启动失败：" + ex.Message, AppInfo.AppName,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return false;
            }

            bool portChanged = _config.Port != port;
            if (portChanged)
            {
                _config.Port = port;
                SaveConfig();
            }
            _firewallConfigured = null;
            UpdateServiceUi();
            UpdateAddressUi();
            SetFooter("服务已启动（端口 " + port + "）。");
            await RefreshFirewallAsync(promptFirewall);
            return true;
        }
        finally
        {
            SetBusy(false);
            UpdateServiceUi();
        }
    }

    private void StopService()
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            _server.Stop();
            UpdateServiceUi();
            UpdateAddressUi();
            SetFooter("服务已停止。");
        }
        catch (Exception ex)
        {
            Log.Error("stop service", ex);
            SetFooter("停止服务失败：" + ex.Message);
        }
        finally
        {
            SetBusy(false);
            UpdateServiceUi();
        }
    }

    private async Task RestartServiceAsync()
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            try
            {
                _server.Stop();
                int port = _server.Start();
                bool portChanged = _config.Port != port;
                if (portChanged)
                {
                    _config.Port = port;
                    SaveConfig();
                }
                _firewallConfigured = null;
                UpdateServiceUi();
                UpdateAddressUi();
                SetFooter("服务已重启（端口 " + port + "）。");
                await RefreshFirewallAsync(true);
            }
            catch (Exception ex)
            {
                Log.Error("restart service", ex);
                SetFooter("重启服务失败：" + ex.Message);
                MessageBox.Show(this, "重启服务失败：" + ex.Message, AppInfo.AppName,
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        finally
        {
            SetBusy(false);
            UpdateServiceUi();
        }
    }

    private async Task RefreshFromButtonAsync()
    {
        if (_busy) return;
        SetBusy(true);
        try
        {
            UpdateAddressUi();
            await RefreshFirewallAsync(false);
            SetFooter("已刷新访问地址。");
        }
        catch (Exception ex)
        {
            Log.Error("refresh address", ex);
            SetFooter("刷新失败：" + ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    // ---------- 其它操作 ----------

    private void CopyToClipboard(string value, string label)
    {
        if (string.IsNullOrEmpty(value))
        {
            SetFooter("当前没有可复制的" + label + "。");
            return;
        }
        try
        {
            Clipboard.SetText(value);
            SetFooter("已复制" + label + "。");
        }
        catch (Exception ex)
        {
            Log.Error("clipboard", ex);
            MessageBox.Show(this, "复制失败，请手动选择对应的文本框复制。", AppInfo.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OpenDestination()
    {
        try
        {
            string dest = _config.Destination;
            if (!Directory.Exists(dest)) Directory.CreateDirectory(dest);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "\"" + dest + "\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Log.Error("open destination", ex);
            MessageBox.Show(this, "无法打开保存目录：" + ex.Message, AppInfo.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OpenLocalPage()
    {
        if (string.IsNullOrEmpty(CurrentUrl))
        {
            SetFooter("当前没有可访问的地址，请先连接局域网。");
            return;
        }
        try
        {
            Process.Start(new ProcessStartInfo { FileName = CurrentUrl, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Log.Error("open local page", ex);
            MessageBox.Show(this, "无法打开浏览器：" + ex.Message, AppInfo.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ShowHelp()
    {
        using var form = new HelpForm();
        form.ShowDialog(this);
    }

    private void OpenShare()
    {
        if (_busy) return;
        using var dialog = new ShareForm(_config, _sharedStore, _server);
        dialog.ShowDialog(this);
    }

    private void OpenChangePassword()
    {
        if (_busy) return;
        using var dialog = new ChangePasswordForm(_config, _store);
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        RefreshConfigUi();
        SetFooter("密码已修改，已登录的手机需要重新输入新密码。");
    }

    private void OpenSettings()
    {
        using var dialog = new SettingsForm(_config, _store);
        DialogResult result = dialog.ShowDialog(this);
        if (dialog.PasswordChanged) RefreshConfigUi();
        if (result != DialogResult.OK)
        {
            if (dialog.PasswordChanged)
            {
                SetFooter("密码已修改，已登录的手机需要重新输入新密码。");
            }
            return;
        }

        string dest = dialog.SelectedDestination;
        string error;
        if (!DestinationUtil.EnsureDirectory(dest, out error))
        {
            if (dialog.PasswordChanged)
            {
                SetFooter("密码已修改，已登录的手机需要重新输入新密码。");
            }
            MessageBox.Show(this, "保存目录不可用：" + error, AppInfo.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        _config.Destination = dest;
        _config.PreferIp = dialog.SelectedPreferIp ?? "";
        SaveConfig();
        RefreshConfigUi();
        SetFooter(dialog.PasswordChanged
            ? "设置已保存；密码已修改，已登录的手机需要重新输入新密码。"
            : "设置已保存。");
    }

    private void ToggleAutoStart()
    {
        _config.AutoStart = !_config.AutoStart;
        AutoStartHelper.Set(_config.AutoStart, AppInfo.ExePath);
        SaveConfig();
        UpdateServiceUi();
        SetFooter(_config.AutoStart ? "已启用登录自启。" : "已关闭登录自启。");
    }

    private void RegenerateCredentials()
    {
        if (_busy) return;
        DialogResult result = MessageBox.Show(this,
            "重新生成后，旧的访问地址和密码会立即失效，已登录的手机也需要重新登录；\r\n需要重新复制地址/密码或重新扫码。继续吗？",
            AppInfo.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (result != DialogResult.Yes) return;

        CryptoUtil.RegenerateCredentials(_config);
        SaveConfig();
        _txtPassword.Text = _config.Password;
        _txtPassword.SelectionStart = 0;
        _txtPassword.SelectionLength = 0;
        UpdateAddressUi();
        UpdateServiceUi();
        SetFooter("已重新生成访问地址和密码，旧地址已失效。");
    }

    private void RequestExit()
    {
        DialogResult result = MessageBox.Show(this,
            "退出程序将停止上传服务。确定退出吗？",
            AppInfo.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (result == DialogResult.Yes)
        {
            ExitRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void SaveConfig()
    {
        try
        {
            _store.Save(_config);
        }
        catch (Exception ex)
        {
            Log.Error("save config", ex);
            MessageBox.Show(this, "保存配置失败：" + ex.Message, AppInfo.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ---------- 生命周期 ----------

    protected override async void OnShown(EventArgs e)
    {
        base.OnShown(e);
        if (_shownOnce) return;
        _shownOnce = true;
        UpdateServiceUi();
        UpdateAddressUi();
        try
        {
            await RefreshFirewallAsync(_autoPromptFirewall);
        }
        catch (Exception ex)
        {
            Log.Error("firewall check on shown", ex);
        }
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible && _shownOnce)
        {
            UpdateAddressUi();
            _ = RefreshFirewallAsync(false);
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel) return;
        bool mustClose = _allowClose ||
                         e.CloseReason == CloseReason.WindowsShutDown ||
                         e.CloseReason == CloseReason.ApplicationExitCall;
        if (!mustClose)
        {
            e.Cancel = true;
            Hide();
            HiddenToTray?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        NetworkChange.NetworkAddressChanged -= OnNetworkAddressChanged;
        try { _server.Stop(); } catch { }
        _picQr.Image = null;
        _qrBitmap?.Dispose();
        _qrBitmap = null;
        base.OnFormClosed(e);
    }

    public void ShowFromTray()
    {
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
        UpdateAddressUi();
        _ = RefreshFirewallAsync(false);
    }

    public void CloseForExit()
    {
        _allowClose = true;
        Close();
    }

    private void OnNetworkAddressChanged(object sender, EventArgs e)
    {
        if (IsDisposed) return;
        _ = Task.Delay(900).ContinueWith(_ =>
        {
            if (IsDisposed) return;
            try
            {
                if (IsHandleCreated)
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (!IsDisposed) UpdateAddressUi();
                    }));
                }
            }
            catch
            {
            }
        });
    }
}
