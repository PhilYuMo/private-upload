using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PrivateUpload;

internal sealed class WizardForm : Form
{
    private readonly TextBox _txtDestination;
    private readonly CheckBox _chkAutoStart;

    public string SelectedDestination { get; private set; } = "";
    public bool AutoStart { get; private set; }

    public WizardForm(AppConfig config, bool firstRun, string destinationError)
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = firstRun ? "私密上传 - 首次设置" : "私密上传 - 设置保存目录";
        ClientSize = new Size(700, 466);
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        BackColor = UiTheme.Canvas;
        Font = UiTheme.Font(9.5f);
        Icon = ResourceLoader.LoadAppIcon(32, 32);

        Icon icon = ResourceLoader.LoadAppIcon(48, 48);
        var picture = new PictureBox
        {
            Location = new Point(28, 20),
            Size = new Size(48, 48),
            SizeMode = PictureBoxSizeMode.StretchImage,
            Image = icon.ToBitmap(),
            BackColor = UiTheme.Canvas,
        };
        Controls.Add(picture);

        Controls.Add(new Label
        {
            Text = AppInfo.AppName,
            AutoSize = true,
            Font = UiTheme.Font(22, FontStyle.Bold),
            ForeColor = UiTheme.Text,
            BackColor = UiTheme.Canvas,
            Location = new Point(88, 16),
        });
        Controls.Add(new Label
        {
            Text = "手机扫码上传 · 自动保存到电脑",
            AutoSize = true,
            Font = UiTheme.Font(9f),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.Canvas,
            Location = new Point(88, 56),
        });

        string description = firstRun
            ? "首次使用，请确认保存目录和登录自启选项。"
            : "当前保存目录不可用，请重新选择保存目录。";
        if (!firstRun && !string.IsNullOrWhiteSpace(destinationError))
        {
            description += "（" + destinationError + "）";
        }
        Controls.Add(new Label
        {
            Text = description,
            AutoSize = false,
            Size = new Size(644, 26),
            Font = UiTheme.Font(9.5f),
            ForeColor = UiTheme.Text,
            BackColor = UiTheme.Canvas,
            Location = new Point(28, 98),
            AutoEllipsis = true,
            TextAlign = ContentAlignment.MiddleLeft,
        });

        Controls.Add(new Label
        {
            Text = "保存目录",
            AutoSize = true,
            Font = UiTheme.Font(9f),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.Canvas,
            Location = new Point(28, 134),
        });

        _txtDestination = new TextBox
        {
            Location = new Point(28, 158),
            Size = new Size(520, 32),
            Text = config.Destination ?? "",
            Font = UiTheme.Font(9.5f),
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
            BorderStyle = BorderStyle.FixedSingle,
        };
        Controls.Add(_txtDestination);

        Button browse = UiTheme.MakeButton("浏览...", false);
        browse.Location = new Point(560, 156);
        browse.Size = new Size(96, 34);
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
        Controls.Add(browse);

        _chkAutoStart = new CheckBox
        {
            Text = "登录 Windows 后自动启动（推荐）",
            AutoSize = false,
            Location = new Point(28, 212),
            Size = new Size(420, 26),
            Checked = config.AutoStart,
            BackColor = UiTheme.Canvas,
            ForeColor = UiTheme.Text,
            Font = UiTheme.Font(9.5f),
        };
        Controls.Add(_chkAutoStart);

        var info = new RoundedPanel
        {
            Location = new Point(28, 252),
            Size = new Size(644, 112),
        };
        Controls.Add(info);

        string[] lines =
        {
            "· 首次启动会请求管理员权限，用于放行 Windows 防火墙端口。",
            "· 手机与电脑需在同一局域网；程序不向局域网广播设备。",
            "· 文件按原文件名保存；重名不会覆盖，自动加 (1)。",
            "· 默认目录 D:\\Private Share；若电脑没有 D 盘，会改用用户目录。",
        };
        for (int i = 0; i < lines.Length; i++)
        {
            info.Controls.Add(new Label
            {
                Text = lines[i],
                AutoSize = false,
                Size = new Size(608, 22),
                Location = new Point(18, 12 + i * 23),
                Font = UiTheme.Font(8.5f),
                ForeColor = UiTheme.Muted,
                BackColor = Color.White,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoEllipsis = true,
            });
        }

        Button cancel = UiTheme.MakeButton("取消", false);
        cancel.Location = new Point(480, 408);
        cancel.Size = new Size(84, 34);
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        Controls.Add(cancel);

        Button ok = UiTheme.MakeButton(firstRun ? "完成并启动" : "确定", true);
        ok.Location = new Point(574, 408);
        ok.Size = new Size(98, 34);
        ok.Click += (_, _) => Confirm();
        Controls.Add(ok);

        AcceptButton = ok;
        CancelButton = cancel;

        Shown += (_, _) =>
        {
            _txtDestination.Focus();
            _txtDestination.SelectionStart = _txtDestination.Text.Length;
        };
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
        AutoStart = _chkAutoStart.Checked;
        DialogResult = DialogResult.OK;
        Close();
    }
}
