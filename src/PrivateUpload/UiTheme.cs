using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace PrivateUpload;

internal static class UiTheme
{
    public static readonly Color Canvas = Color.FromArgb(243, 246, 251);
    public static readonly Color Card = Color.White;
    public static readonly Color Text = Color.FromArgb(23, 32, 46);
    public static readonly Color Muted = Color.FromArgb(100, 116, 139);
    public static readonly Color Accent = Color.FromArgb(37, 99, 235);
    public static readonly Color AccentHover = Color.FromArgb(29, 78, 216);
    public static readonly Color AccentDown = Color.FromArgb(30, 64, 175);
    public static readonly Color Green = Color.FromArgb(22, 163, 74);
    public static readonly Color Red = Color.FromArgb(220, 38, 38);
    public static readonly Color Amber = Color.FromArgb(180, 83, 9);
    public static readonly Color Border = Color.FromArgb(226, 232, 240);
    public static readonly Color ButtonBorder = Color.FromArgb(203, 213, 225);
    public static readonly Color Hover = Color.FromArgb(241, 245, 249);
    public static readonly Color InputBack = Color.White;

    public static Font Font(float size, FontStyle style = FontStyle.Regular)
    {
        return new Font("Microsoft YaHei UI", size, style);
    }

    public static Button MakeButton(string text, bool primary = false)
    {
        var button = new Button
        {
            Text = text,
            AutoSize = false,
            FlatStyle = FlatStyle.Flat,
            Cursor = Cursors.Hand,
            Font = Font(9.5f, FontStyle.Bold),
            UseVisualStyleBackColor = false,
        };
        button.FlatAppearance.BorderSize = 1;
        if (primary)
        {
            button.BackColor = Accent;
            button.ForeColor = Color.White;
            button.FlatAppearance.BorderColor = Accent;
            button.FlatAppearance.MouseOverBackColor = AccentHover;
            button.FlatAppearance.MouseDownBackColor = AccentDown;
        }
        else
        {
            button.BackColor = Color.White;
            button.ForeColor = Text;
            button.FlatAppearance.BorderColor = ButtonBorder;
            button.FlatAppearance.MouseOverBackColor = Hover;
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(226, 232, 240);
        }
        return button;
    }

    public static Label MakeLabel(string text, Font font = null, Color? color = null, Color? backColor = null)
    {
        return new Label
        {
            Text = text,
            AutoSize = true,
            Font = font ?? Font(9.5f),
            ForeColor = color ?? Text,
            BackColor = backColor ?? Color.Transparent,
        };
    }

    public static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        var path = new GraphicsPath();
        if (d <= 0 || bounds.Width <= 0 || bounds.Height <= 0)
        {
            path.AddRectangle(bounds);
            return path;
        }
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal sealed class RoundedPanel : Panel
{
    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public int Radius { get; set; } = 14;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color Fill { get; set; } = Color.White;

    [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
    public Color BorderColor { get; set; } = UiTheme.Border;

    public RoundedPanel()
    {
        SetStyle(
            ControlStyles.UserPaint |
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        BackColor = UiTheme.Canvas;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new Rectangle(1, 1, Width - 3, Height - 3);
        using GraphicsPath path = UiTheme.RoundedRect(rect, Radius);
        using var brush = new SolidBrush(Fill);
        using var pen = new Pen(BorderColor, 1f);
        e.Graphics.FillPath(brush, path);
        e.Graphics.DrawPath(pen, path);
    }
}
