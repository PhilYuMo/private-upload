using System.Drawing;
using System.Windows.Forms;

namespace PrivateUpload;

internal sealed class HelpForm : Form
{
    public HelpForm()
    {
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = "使用说明";
        ClientSize = new Size(700, 560);
        StartPosition = FormStartPosition.CenterParent;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        BackColor = Color.White;
        Font = UiTheme.Font(9.5f);
        Icon = ResourceLoader.LoadAppIcon(32, 32);

        var text = new TextBox
        {
            Location = new Point(18, 16),
            Size = new Size(664, 484),
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.None,
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
            Font = UiTheme.Font(9.5f),
            WordWrap = true,
            TabStop = false,
            Text = ResourceLoader.ReadText("help.txt"),
        };
        Controls.Add(text);

        Button close = UiTheme.MakeButton("关闭", true);
        close.Location = new Point(596, 514);
        close.Size = new Size(86, 32);
        close.Click += (_, _) => Close();
        Controls.Add(close);
        AcceptButton = close;
        CancelButton = close;
    }
}
