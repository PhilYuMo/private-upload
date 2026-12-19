using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace PrivateUpload;

internal sealed class ShareForm : Form
{
    private readonly AppConfig _config;
    private readonly SharedFilesStore _store;
    private readonly UploadServer _server;
    private readonly ListView _lvFiles;
    private readonly ListView _lvTexts;
    private readonly TextBox _txtPreview;
    private readonly Label _lblStatus;
    private readonly List<TextMessage> _messages = new();
    private bool _suppressTextSelection;

    public ShareForm(AppConfig config, SharedFilesStore store, UploadServer server)
    {
        _config = config;
        _store = store;
        _server = server;

        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96F, 96F);
        Text = "手机互传";
        ClientSize = new Size(780, 624);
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
            Text = "手机互传",
            AutoSize = true,
            Font = UiTheme.Font(16, FontStyle.Bold),
            ForeColor = UiTheme.Text,
            BackColor = UiTheme.Canvas,
            Location = new Point(24, 14),
        });

        // ---------- 电脑 → 手机 ----------
        var sendCard = new RoundedPanel
        {
            Location = new Point(20, 50),
            Size = new Size(740, 230),
        };
        Controls.Add(sendCard);

        sendCard.Controls.Add(MakeCardLabel("电脑 → 手机：发送文件", 18, 12, 10f, FontStyle.Bold, UiTheme.Text));
        sendCard.Controls.Add(MakeCardLabel(
            "添加后，手机打开原访问地址，在“电脑文件”里下载；文件不会复制，读取的是电脑上的原文件。",
            18, 36, 8.5f, FontStyle.Regular, UiTheme.Muted));

        _lvFiles = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = true,
            GridLines = false,
            Location = new Point(18, 60),
            Size = new Size(704, 112),
            Font = UiTheme.Font(9f),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
        };
        _lvFiles.Columns.Add("文件名", 430);
        _lvFiles.Columns.Add("大小", 90);
        _lvFiles.Columns.Add("状态", 150);
        sendCard.Controls.Add(_lvFiles);

        Button add = UiTheme.MakeButton("添加文件...", true);
        add.Location = new Point(18, 184);
        add.Size = new Size(110, 32);
        add.Click += (_, _) => AddFiles();
        sendCard.Controls.Add(add);

        Button remove = UiTheme.MakeButton("移除所选", false);
        remove.Location = new Point(136, 184);
        remove.Size = new Size(110, 32);
        remove.Click += (_, _) => RemoveSelectedFiles();
        sendCard.Controls.Add(remove);

        Button clear = UiTheme.MakeButton("清空列表", false);
        clear.Location = new Point(254, 184);
        clear.Size = new Size(100, 32);
        clear.Click += (_, _) => ClearFiles();
        sendCard.Controls.Add(clear);

        Button refresh = UiTheme.MakeButton("刷新", false);
        refresh.Location = new Point(362, 184);
        refresh.Size = new Size(80, 32);
        refresh.Click += (_, _) =>
        {
            RefreshFiles();
            _lblStatus.Text = "已刷新发送列表。";
        };
        sendCard.Controls.Add(refresh);

        // ---------- 手机 → 电脑 ----------
        var receiveCard = new RoundedPanel
        {
            Location = new Point(20, 292),
            Size = new Size(740, 272),
        };
        Controls.Add(receiveCard);

        receiveCard.Controls.Add(MakeCardLabel("手机 → 电脑：收到的文字", 18, 12, 10f, FontStyle.Bold, UiTheme.Text));
        receiveCard.Controls.Add(MakeCardLabel(
            "手机上打开原访问地址，在“发送文字”里粘贴后发送；文字同时保存为 txt 文件，最多 10000 字。",
            18, 36, 8.5f, FontStyle.Regular, UiTheme.Muted));

        _lvTexts = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            HideSelection = false,
            MultiSelect = false,
            GridLines = false,
            Location = new Point(18, 60),
            Size = new Size(310, 160),
            Font = UiTheme.Font(9f),
            BorderStyle = BorderStyle.FixedSingle,
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
        };
        _lvTexts.Columns.Add("收到时间", 96);
        _lvTexts.Columns.Add("内容预览", 196);
        _lvTexts.SelectedIndexChanged += (_, _) => ShowSelectedText();
        receiveCard.Controls.Add(_lvTexts);

        _txtPreview = new TextBox
        {
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            WordWrap = true,
            Location = new Point(338, 60),
            Size = new Size(384, 160),
            Font = UiTheme.Font(9.5f),
            BackColor = Color.White,
            ForeColor = UiTheme.Text,
            BorderStyle = BorderStyle.FixedSingle,
        };
        receiveCard.Controls.Add(_txtPreview);

        Button copy = UiTheme.MakeButton("复制文字", true);
        copy.Location = new Point(18, 232);
        copy.Size = new Size(104, 32);
        copy.Click += (_, _) => CopySelectedText();
        receiveCard.Controls.Add(copy);

        Button openFolder = UiTheme.MakeButton("打开文字文件夹", false);
        openFolder.Location = new Point(130, 232);
        openFolder.Size = new Size(130, 32);
        openFolder.Click += (_, _) => OpenTextFolder();
        receiveCard.Controls.Add(openFolder);

        _lblStatus = new Label
        {
            AutoSize = false,
            Location = new Point(24, 574),
            Size = new Size(640, 24),
            Font = UiTheme.Font(8.5f),
            ForeColor = UiTheme.Muted,
            BackColor = UiTheme.Canvas,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
            Text = "从发送列表移除文件不会删除电脑上的原文件。",
        };
        Controls.Add(_lblStatus);

        Button close = UiTheme.MakeButton("关闭", false);
        close.Location = new Point(676, 574);
        close.Size = new Size(84, 34);
        close.Click += (_, _) => Close();
        Controls.Add(close);
        CancelButton = close;

        _server.TextReceived += OnTextReceived;

        RefreshFiles();
        LoadMessages();
    }

    private static Label MakeCardLabel(string text, int x, int y, float size, FontStyle style, Color color)
    {
        return new Label
        {
            Text = text,
            AutoSize = false,
            Location = new Point(x, y),
            Size = new Size(704, style == FontStyle.Bold ? 22 : 20),
            Font = UiTheme.Font(size, style),
            ForeColor = color,
            BackColor = Color.White,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };
    }

    private static string FormatSize(long bytes)
    {
        if (bytes < 1024) return bytes + " B";
        if (bytes < 1024L * 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
        if (bytes < 1024L * 1024 * 1024) return (bytes / (1024.0 * 1024)).ToString("0.0") + " MB";
        return (bytes / (1024.0 * 1024 * 1024)).ToString("0.00") + " GB";
    }

    // ---------- 电脑 → 手机 ----------

    private void RefreshFiles()
    {
        _lvFiles.BeginUpdate();
        try
        {
            _lvFiles.Items.Clear();
            foreach (SharedFileInfo file in _store.Snapshot())
            {
                var item = new ListViewItem(file.Name);
                item.SubItems.Add(file.Available ? FormatSize(file.Size) : "-");
                item.SubItems.Add(file.Available ? "可下载" : "文件不存在");
                item.Tag = file.Id;
                if (!file.Available) item.ForeColor = UiTheme.Muted;
                _lvFiles.Items.Add(item);
            }
        }
        finally
        {
            _lvFiles.EndUpdate();
        }
    }

    private void AddFiles()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "选择要发送给手机的文件",
            Multiselect = true,
            CheckFileExists = true,
            Filter = "所有文件 (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        int added = 0;
        int skipped = 0;
        string lastError = "";
        foreach (string path in dialog.FileNames)
        {
            (bool ok, string error) = _store.Add(path);
            if (ok)
            {
                added++;
            }
            else
            {
                skipped++;
                lastError = error;
            }
        }
        RefreshFiles();
        if (skipped == 0)
        {
            _lblStatus.Text = "已添加 " + added + " 个文件到发送列表。";
        }
        else
        {
            _lblStatus.Text = "已添加 " + added + " 个文件；另有 " + skipped + " 个未添加（" + lastError + "）。";
        }
    }

    private void RemoveSelectedFiles()
    {
        var ids = new List<string>();
        foreach (ListViewItem item in _lvFiles.SelectedItems)
        {
            if (item.Tag is string id) ids.Add(id);
        }
        if (ids.Count == 0)
        {
            _lblStatus.Text = "请先在列表中选择要移除的文件。";
            return;
        }
        int removed = 0;
        foreach (string id in ids)
        {
            if (_store.Remove(id)) removed++;
        }
        RefreshFiles();
        _lblStatus.Text = "已从发送列表移除 " + removed + " 个文件（原文件未删除）。";
    }

    private void ClearFiles()
    {
        if (_lvFiles.Items.Count == 0)
        {
            _lblStatus.Text = "发送列表已经是空的。";
            return;
        }
        DialogResult result = MessageBox.Show(this,
            "清空发送列表？\r\n手机将无法再下载这些文件，但不会删除电脑上的原文件。",
            AppInfo.AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Question);
        if (result != DialogResult.Yes) return;
        _store.Clear();
        RefreshFiles();
        _lblStatus.Text = "已清空发送列表（原文件未删除）。";
    }

    // ---------- 手机 → 电脑 ----------

    private void LoadMessages()
    {
        _messages.Clear();
        _messages.AddRange(TextInbox.LoadRecent(_config.Destination));
        RebuildTextList();
    }

    private void RebuildTextList()
    {
        _suppressTextSelection = true;
        _lvTexts.BeginUpdate();
        try
        {
            _lvTexts.Items.Clear();
            foreach (TextMessage message in _messages)
            {
                var item = new ListViewItem(message.ReceivedAt.ToString("MM-dd HH:mm:ss"));
                item.SubItems.Add(Preview(message.Content));
                item.Tag = message;
                _lvTexts.Items.Add(item);
            }
        }
        finally
        {
            _lvTexts.EndUpdate();
            _suppressTextSelection = false;
        }
        if (_lvTexts.Items.Count > 0)
        {
            _lvTexts.Items[0].Selected = true;
            _lvTexts.Items[0].Focused = true;
            _lvTexts.EnsureVisible(0);
            _txtPreview.Text = _messages[0].Content;
        }
        else
        {
            _txtPreview.Text = "";
        }
    }

    private static string Preview(string content)
    {
        string text = (content ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
        if (text.Length > 40) text = text[..40] + "…";
        return text;
    }

    private void ShowSelectedText()
    {
        if (_suppressTextSelection) return;
        if (_lvTexts.SelectedItems.Count == 0)
        {
            _txtPreview.Text = "";
            return;
        }
        if (_lvTexts.SelectedItems[0].Tag is TextMessage message)
        {
            _txtPreview.Text = message.Content;
        }
    }

    private void OnTextReceived(TextMessage message)
    {
        if (IsDisposed || !IsHandleCreated) return;
        try
        {
            BeginInvoke((Action)(() =>
            {
                if (IsDisposed) return;
                _messages.Insert(0, message);
                while (_messages.Count > TextInbox.RecentLimit) _messages.RemoveAt(_messages.Count - 1);
                RebuildTextList();
                _lblStatus.Text = "收到手机文字：" + message.SavedName;
            }));
        }
        catch
        {
        }
    }

    private void CopySelectedText()
    {
        if (_lvTexts.SelectedItems.Count == 0)
        {
            _lblStatus.Text = "请先在左边列表中选择一条文字。";
            return;
        }
        if (_lvTexts.SelectedItems[0].Tag is not TextMessage message) return;
        try
        {
            Clipboard.SetText(message.Content ?? "");
            _lblStatus.Text = "已复制文字到剪贴板。";
        }
        catch (Exception ex)
        {
            Log.Error("clipboard", ex);
            MessageBox.Show(this, "复制失败：" + ex.Message, AppInfo.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void OpenTextFolder()
    {
        try
        {
            string folder = TextInbox.Folder(_config.Destination);
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "\"" + folder + "\"",
                UseShellExecute = true,
            });
        }
        catch (Exception ex)
        {
            Log.Error("open text folder", ex);
            MessageBox.Show(this, "无法打开文字文件夹：" + ex.Message, AppInfo.AppName,
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _server.TextReceived -= OnTextReceived;
        base.OnFormClosed(e);
    }
}
