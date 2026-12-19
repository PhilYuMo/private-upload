using System.Drawing;
using System.Windows.Forms;

namespace PrivateUpload;

internal sealed class ChangePasswordForm : Form
{
    private readonly AppConfig _config;
    private readonly ConfigStore _store;
    private readonly TextBox _txtNew;
    private readonly TextBox _txtConfirm;
    private readonly CheckBox _chkShow;
    private readonly Label _lblError;

    public ChangePasswordForm(AppConfig config, ConfigStore store)
    {
        _config = config;
        _store = store;

        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = "修改密码";
        ClientSize = new Size(460, 344);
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
            Text = "修改密码",
            AutoSize = true,
            Font = UiTheme.Font(16, FontStyle.Bold),
            ForeColor = UiTheme.Text,
            BackColor = UiTheme.Canvas,
            Location = new Point(24, 14),
        });

        var card = new RoundedPanel
        {
            Location = new Point(20, 52),
            Size = new Size(420, 168),
        };
        Controls.Add(card);

        card.Controls.Add(new Label
        {
            Text = "新密码（4–32 位字母、数字或英文符号）",
            AutoSize = true,
            Font = UiTheme.Font(9f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.White,
            Location = new Point(18, 14),
        });

        _txtNew = new TextBox
        {
            Location = new Point(18, 38),
            Size = new Size(384, 30),
            Font = UiTheme.Font(9.5f),
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            UseSystemPasswordChar = true,
            MaxLength = CryptoUtil.PasswordMaxLength,
        };
        _txtNew.TextChanged += (_, _) => _lblError.Text = "";
        card.Controls.Add(_txtNew);

        card.Controls.Add(new Label
        {
            Text = "确认新密码",
            AutoSize = true,
            Font = UiTheme.Font(9f),
            ForeColor = UiTheme.Muted,
            BackColor = Color.White,
            Location = new Point(18, 78),
        });

        _txtConfirm = new TextBox
        {
            Location = new Point(18, 102),
            Size = new Size(384, 30),
            Font = UiTheme.Font(9.5f),
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
            BorderStyle = BorderStyle.FixedSingle,
            UseSystemPasswordChar = true,
            MaxLength = CryptoUtil.PasswordMaxLength,
        };
        _txtConfirm.TextChanged += (_, _) => _lblError.Text = "";
        card.Controls.Add(_txtConfirm);

        _chkShow = new CheckBox
        {
            Text = "显示密码",
            AutoSize = false,
            Location = new Point(18, 138),
            Size = new Size(120, 24),
            BackColor = Color.White,
            ForeColor = UiTheme.Muted,
            Font = UiTheme.Font(9f),
            FlatStyle = FlatStyle.Standard,
        };
        _chkShow.CheckedChanged += (_, _) =>
        {
            bool mask = !_chkShow.Checked;
            _txtNew.UseSystemPasswordChar = mask;
            _txtConfirm.UseSystemPasswordChar = mask;
        };
        card.Controls.Add(_chkShow);

        _lblError = new Label
        {
            AutoSize = false,
            Location = new Point(24, 226),
            Size = new Size(412, 22),
            Font = UiTheme.Font(8.5f),
            ForeColor = UiTheme.Red,
            BackColor = UiTheme.Canvas,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };
        Controls.Add(_lblError);

        Controls.Add(new Label
        {
            Text = "修改后立即生效，已登录的手机会要求重新输入密码；\r\n访问地址和二维码不变。",
            AutoSize = false,
            Location = new Point(24, 248),
            Size = new Size(412, 36),
            Font = UiTheme.Font(8.5f),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.Canvas,
            TextAlign = ContentAlignment.TopLeft,
        });

        Button random = UiTheme.MakeButton("生成随机密码", false);
        random.Location = new Point(20, 294);
        random.Size = new Size(132, 34);
        random.Click += (_, _) =>
        {
            _txtNew.Text = CryptoUtil.NewPassword();
            _txtConfirm.Text = _txtNew.Text;
            _chkShow.Checked = true;
            _lblError.Text = "";
            _txtNew.Focus();
        };
        Controls.Add(random);

        Button cancel = UiTheme.MakeButton("取消", false);
        cancel.Location = new Point(268, 294);
        cancel.Size = new Size(84, 34);
        cancel.Click += (_, _) =>
        {
            DialogResult = DialogResult.Cancel;
            Close();
        };
        Controls.Add(cancel);

        Button ok = UiTheme.MakeButton("确定", true);
        ok.Location = new Point(364, 294);
        ok.Size = new Size(84, 34);
        ok.Click += (_, _) => Confirm();
        Controls.Add(ok);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    private void Confirm()
    {
        string password = _txtNew.Text;
        if (!CryptoUtil.IsValidPassword(password, out string error))
        {
            _lblError.Text = error;
            _txtNew.Focus();
            return;
        }
        if (!string.Equals(password, _txtConfirm.Text, StringComparison.Ordinal))
        {
            _lblError.Text = "两次输入的密码不一致。";
            _txtConfirm.Focus();
            return;
        }
        if (CryptoUtil.FixedTimeEquals(password, _config.Password))
        {
            _lblError.Text = "新密码不能与当前密码相同，请换一个。";
            _txtNew.Focus();
            return;
        }

        string oldPassword = _config.Password;
        string oldSalt = _config.SessionSalt;
        CryptoUtil.ChangePassword(_config, password);
        try
        {
            _store.Save(_config);
        }
        catch (Exception ex)
        {
            _config.Password = oldPassword;
            _config.SessionSalt = oldSalt;
            Log.Error("save password", ex);
            _lblError.Text = "保存密码失败：" + ex.Message;
            return;
        }
        DialogResult = DialogResult.OK;
        Close();
    }
}
