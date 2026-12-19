using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PrivateUpload;

internal sealed class SettingsForm : Form
{
    private readonly AppConfig _config;
    private readonly ConfigStore _store;
    private readonly TextBox _txtDestination;
    private readonly ComboBox _cboIp;
    private readonly Label _lblPasswordHint;

    public string SelectedDestination { get; private set; } = "";
    public string SelectedPreferIp { get; private set; } = "";
    public bool PasswordChanged { get; private set; }

    public SettingsForm(AppConfig config, ConfigStore store)
    {
        _config = config;
        _store = store;

        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = "设置";
        ClientSize = new Size(620, 428);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = UiTheme.Canvas;
        Font = UiTheme.Font(9.5f);
        Icon = ResourceLoader.LoadAppIcon(32, 32);

        Controls.Add(new Label
        {
            Text = "设置",
            AutoSize = true,
            Font = UiTheme.Font(16, FontStyle.Bold),
            ForeColor = UiTheme.Text,
            BackColor = UiTheme.Canvas,
            Location = new Point(24, 16),
        });

        var card = new RoundedPanel
        {
            Location = new Point(20, 58),
            Size = new Size(580, 300),
        };
        Controls.Add(card);

        card.Controls.Add(new Label
        {
            Text = "保存目录",
            AutoSize = true,
            Font = UiTheme.Font(9f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.White,
            Location = new Point(18, 18),
        });

        _txtDestination = new TextBox
        {
            Location = new Point(18, 42),
            Size = new Size(430, 30),
            Text = config.Destination ?? "",
            Font = UiTheme.Font(9.5f),
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
            BorderStyle = BorderStyle.FixedSingle,
        };
        card.Controls.Add(_txtDestination);

        Button browse = UiTheme.MakeButton("浏览...", false);
        browse.Location = new Point(458, 40);
        browse.Size = new Size(96, 32);
        browse.Click += (_, _) =>
        {
            using var dialog = new FolderBrowserDialog
            {
                Description = "选择手机上传文件的保存目录",
                SelectedPath = Directory.Exists(_txtDestination.Text.Trim()) ? _txtDestination.Text.Trim() : "",
            };
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                _txtDestination.Text = dialog.SelectedPath;
            }
        };
        card.Controls.Add(browse);

        card.Controls.Add(new Label
        {
            Text = "局域网地址",
            AutoSize = true,
            Font = UiTheme.Font(9f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.White,
            Location = new Point(18, 90),
        });

        _cboIp = new ComboBox
        {
            Location = new Point(18, 114),
            Size = new Size(430, 32),
            DropDownStyle = ComboBoxStyle.DropDownList,
            Font = UiTheme.Font(9.5f),
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
            FlatStyle = FlatStyle.Flat,
        };
        card.Controls.Add(_cboIp);
        ReloadIps(config.PreferIp);

        Button refresh = UiTheme.MakeButton("重新检测", false);
        refresh.Location = new Point(458, 112);
        refresh.Size = new Size(96, 32);
        refresh.Click += (_, _) =>
        {
            string current = (_cboIp.SelectedItem as IpChoice)?.Value ?? "";
            ReloadIps(current);
        };
        card.Controls.Add(refresh);

        card.Controls.Add(new Label
        {
            Text = "有多块网卡时，请选择手机能访问到的那个地址；“自动检测”会优先使用有网关的网卡。",
            AutoSize = false,
            Size = new Size(544, 38),
            Location = new Point(18, 156),
            Font = UiTheme.Font(8.5f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.White,
            TextAlign = ContentAlignment.TopLeft,
        });

        card.Controls.Add(new Label
        {
            Text = "配置文件：" + store.FilePath,
            AutoSize = false,
            Size = new Size(544, 20),
            Location = new Point(18, 206),
            Font = UiTheme.Font(8.5f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.White,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        });

        Button changePassword = UiTheme.MakeButton("修改密码...", false);
        changePassword.Location = new Point(18, 238);
        changePassword.Size = new Size(120, 34);
        changePassword.Click += (_, _) =>
        {
            using var dialog = new ChangePasswordForm(_config, _store);
            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                PasswordChanged = true;
                _lblPasswordHint.Text = "密码已修改，已登录的手机需要重新登录。";
                _lblPasswordHint.ForeColor = UiTheme.Green;
            }
        };
        card.Controls.Add(changePassword);

        _lblPasswordHint = new Label
        {
            Text = "修改密码后，已登录的手机需要重新输入新密码。",
            AutoSize = false,
            Size = new Size(412, 34),
            Location = new Point(150, 238),
            Font = UiTheme.Font(8.5f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.White,
            TextAlign = ContentAlignment.MiddleLeft,
        };
        card.Controls.Add(_lblPasswordHint);

        Button cancel = UiTheme.MakeButton("取消", false);
        cancel.Location = new Point(420, 378);
        cancel.Size = new Size(84, 34);
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        Controls.Add(cancel);

        Button ok = UiTheme.MakeButton("确定", true);
        ok.Location = new Point(514, 378);
        ok.Size = new Size(84, 34);
        ok.Click += (_, _) => Confirm();
        Controls.Add(ok);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private void ReloadIps(string preferred)
    {
        _cboIp.Items.Clear();
        _cboIp.Items.Add(new IpChoice("自动检测", ""));
        foreach (LanAddress address in NetworkUtil.GetLanAddresses())
        {
            _cboIp.Items.Add(new IpChoice(address.InterfaceName + " · " + address.IpAddress, address.IpAddress));
        }

        int selected = 0;
        if (!string.IsNullOrEmpty(preferred))
        {
            for (int i = 0; i < _cboIp.Items.Count; i++)
            {
                if (_cboIp.Items[i] is IpChoice choice &&
                    string.Equals(choice.Value, preferred, StringComparison.OrdinalIgnoreCase))
                {
                    selected = i;
                    break;
                }
            }
        }
        _cboIp.SelectedIndex = selected;
    }

    private void Confirm()
    {
        string destination = _txtDestination.Text.Trim();
        if (!DestinationUtil.EnsureDirectory(destination, out string error))
        {
            MessageBox.Show(this, "无法使用该保存目录：" + error, AppInfo.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        SelectedDestination = destination;
        SelectedPreferIp = (_cboIp.SelectedItem as IpChoice)?.Value ?? "";
        DialogResult = DialogResult.OK;
        Close();
    }

    private sealed class IpChoice
    {
        public string Value { get; }
        private readonly string _display;

        public IpChoice(string display, string value)
        {
            _display = display;
            Value = value;
        }

        public override string ToString() => _display;
    }
}
