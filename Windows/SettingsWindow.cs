using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

internal sealed class SettingsWindow : Form
{
    private const string WifiAllowed = "已授权";
    private const string WifiDenied = "不可用";
    private const string ClashAllowed = "权限可用";
    private const string ClashDenied = "权限不足";

    private enum TextTone { Normal, Muted, Accent }

    private readonly PaletteLabel status = new PaletteLabel("正在检查 Wi-Fi…");
    private readonly PaletteLabel wifiAccess = new PaletteLabel("", TextTone.Muted);
    private readonly PaletteLabel controlAccess = new PaletteLabel("", TextTone.Muted);
    private readonly PaletteLabel empty = new PaletteLabel("尚未添加 Wi-Fi 规则", TextTone.Muted)
    {
        AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter
    };
    private readonly PictureBox brand = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, TabStop = false };
    private readonly Panel ruleViewport = new Panel
    {
        Dock = DockStyle.Fill, Margin = new Padding(0, 6, 0, 6)
    };
    private readonly ListBox rules = new ListBox
    {
        Dock = DockStyle.Fill, IntegralHeight = false, AccessibleName = "Wi-Fi 规则",
        BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed
    };
    private readonly CheckBox login = new CheckBox
    {
        AutoSize = true, Text = "登录时启动", FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false
    };
    private readonly Font titleFont = new Font("Segoe UI", 23, FontStyle.Bold);
    private readonly Font sectionFont = new Font("Microsoft YaHei UI", 10, FontStyle.Bold);
    private readonly Font statusFont = new Font("Microsoft YaHei UI", 11, FontStyle.Bold);
    private readonly Font guideHeadingFont = new Font("Microsoft YaHei UI", 11, FontStyle.Bold);
    private readonly Font guideTermFont = new Font("Microsoft YaHei UI", 9, FontStyle.Bold);
    private readonly Font guideDetailFont = new Font("Microsoft YaHei UI", 9);
    private readonly Button addCurrent;
    private readonly Button addManual;
    private readonly Button rename;
    private readonly Button remove;
    private readonly Button pause;
    private readonly Button guideButton;
    private readonly Button themeButton;
    private readonly ToolTip tips = new ToolTip();
    private readonly Action<bool> saveTheme;
    private Surface statusPanel;
    private Form guideWindow;
    private WindowPalette palette;
    private bool changingLogin;
    private bool canEdit;

    public bool LoginEnabled { get { return login.Checked; } }
    public bool LoginAvailable { get { return login.Enabled; } }

    public SettingsWindow(Action<string> edit, Action add, Action<string> delete, Action<string> togglePause,
        Action<bool> setLogin, Action openLocation, Action recheck, bool lightTheme = false, Action<bool> saveTheme = null)
    {
        palette = lightTheme ? WindowPalette.Light : WindowPalette.Dark;
        this.saveTheme = saveTheme;
        Text = Program.AppName;
        AutoScaleMode = AutoScaleMode.Font;
        Font = SystemFonts.MessageBoxFont;
        DoubleBuffered = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(680, 650);
        MinimumSize = new Size(610, 620);

        addCurrent = MakeButton("添加当前 Wi-Fi", add, true);
        addManual = MakeButton("手动添加 Wi-Fi", delegate { edit(null); });
        rename = MakeButton("修改 Wi-Fi 名称", delegate { if (rules.SelectedItem != null) edit(((NetworkItem)rules.SelectedItem).Key); });
        remove = MakeButton("允许 Clash", delegate { if (rules.SelectedItem != null) delete(((NetworkItem)rules.SelectedItem).Key); });
        remove.AccessibleDescription = "移除所选 Wi-Fi 的自动关闭规则";
        pause = MakeButton("暂停规则", delegate { if (rules.SelectedItem != null) togglePause(((NetworkItem)rules.SelectedItem).Key); });
        guideButton = MakeIconButton("说明书", OpenGuide, PaintGuideIcon);
        themeButton = MakeIconButton("", ToggleTheme, PaintThemeIcon);

        var layout = Stack(5);
        layout.Padding = new Padding(24, 18, 24, 16);
        layout.RowStyles[3] = new RowStyle(SizeType.Percent, 100);
        layout.Controls.Add(CreateHeader(), 0, 0);
        layout.Controls.Add(CreateStatus(), 0, 1);
        layout.Controls.Add(CreateDiagnostics(openLocation, recheck), 0, 2);
        layout.Controls.Add(CreateRules(), 0, 3);
        login.Margin = new Padding(6, 8, 0, 0);
        layout.Controls.Add(ButtonRow(login, MakeButton("创建桌面快捷方式", CreateDesktopShortcut)), 0, 4);
        Controls.Add(layout);
        RegisterBackgroundClicks(this);
        statusPanel.SizeChanged += delegate { WrapStatus(); };
        ApplyTheme();

        rules.ItemHeight = Font.Height + 17;
        rules.FontChanged += delegate { rules.ItemHeight = rules.Font.Height + 17; };
        rules.DrawItem += DrawRule;
        rules.SelectedIndexChanged += delegate { UpdateButtons(); };
        rules.MouseDown += delegate(object sender, MouseEventArgs args)
        {
            if (!IsRuleRow(args.Location)) ClearSelectionOnClick(sender, args);
        };
        login.CheckedChanged += delegate { if (!changingLogin) setLogin(login.Checked); };
        FormClosing += delegate(object sender, FormClosingEventArgs args)
        {
            if (args.CloseReason != CloseReason.UserClosing) return;
            args.Cancel = true;
            Hide();
        };
    }

    public void SetAppIcon(Icon icon)
    {
        Icon = icon;
        if (brand.Image != null) brand.Image.Dispose();
        using (var stream = typeof(SettingsWindow).Assembly.GetManifestResourceStream("ClashMate.Brand"))
        using (var logo = new Bitmap(stream))
            brand.Image = new Bitmap(logo);
    }

    protected override void OnHandleCreated(EventArgs args)
    {
        base.OnHandleCreated(args);
        SetCaption(Handle);
    }

    protected override void OnShown(EventArgs args)
    {
        // Measure the space taken by the other sections after font and DPI scaling.
        int fixedHeight = Height - ruleViewport.ClientSize.Height;
        Rectangle workArea = Screen.FromControl(this).WorkingArea;
        int heightLimit = workArea.Height - 24;
        int minimumHeight = Math.Max(MinimumSize.Height, fixedHeight + 2 * rules.ItemHeight);
        MinimumSize = new Size(MinimumSize.Width, Math.Min(minimumHeight, heightLimit));
        Height = Math.Min(Height, heightLimit);
        if (StartPosition == FormStartPosition.CenterScreen) Top = workArea.Top + (workArea.Height - Height) / 2;
        base.OnShown(args);
    }

    private void ToggleTheme()
    {
        palette = palette.IsDark ? WindowPalette.Light : WindowPalette.Dark;
        ApplyTheme();
        if (saveTheme == null) return;
        try { saveTheme(!palette.IsDark); }
        catch (Exception error) { ShowError("无法保存外观偏好\n" + error.Message); }
    }

    private void ApplyTheme()
    {
        BackColor = palette.Canvas;
        ForeColor = palette.Ink;
        ruleViewport.BackColor = palette.Card;
        rules.BackColor = palette.Card;
        rules.ForeColor = palette.Ink;
        login.BackColor = palette.Canvas;
        login.ForeColor = palette.Ink;
        themeButton.AccessibleName = palette.IsDark ? "切换到浅色" : "切换到暗色";
        themeButton.AccessibleDescription = palette.IsDark ? "当前使用暗色主题" : "当前使用浅色主题";
        tips.SetToolTip(themeButton, themeButton.AccessibleName);
        ApplyControlColors(this);
        if (guideWindow != null) ApplyGuideTheme();
        if (IsHandleCreated) SetCaption(Handle);
        Invalidate(true);
    }

    private Button MakeIconButton(string label, Action action, PaintEventHandler paint)
    {
        var button = MakeButton("", action);
        button.AccessibleName = label;
        button.AutoSize = false;
        button.Size = new Size(42, 42);
        button.Padding = Padding.Empty;
        button.Paint += paint;
        tips.SetToolTip(button, label);
        return button;
    }

    private void PaintGuideIcon(object sender, PaintEventArgs args)
    {
        Graphics graphics = args.Graphics;
        GraphicsState previous = graphics.Save();
        try
        {
            float size = Math.Min(guideButton.ClientSize.Width, guideButton.ClientSize.Height) * 0.55f;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TranslateTransform((guideButton.ClientSize.Width - size) / 2, (guideButton.ClientSize.Height - size) / 2);
            graphics.ScaleTransform(size / 24, size / 24);
            using (var pen = new Pen(palette.Ink, 1.6f) { LineJoin = LineJoin.Round })
            using (var book = new GraphicsPath())
            {
                book.AddBezier(12, 6, 9, 3.5f, 5, 3.5f, 2.5f, 5);
                book.AddLine(2.5f, 5, 2.5f, 18.5f);
                book.AddBezier(2.5f, 18.5f, 5, 17, 9, 17, 12, 20);
                book.AddBezier(12, 20, 15, 17, 19, 17, 21.5f, 18.5f);
                book.AddLine(21.5f, 18.5f, 21.5f, 5);
                book.AddBezier(21.5f, 5, 19, 3.5f, 15, 3.5f, 12, 6);
                book.CloseFigure();
                graphics.DrawPath(pen, book);
                graphics.DrawLine(pen, 12, 6, 12, 20);
            }
        }
        finally { graphics.Restore(previous); }
    }

    private void PaintThemeIcon(object sender, PaintEventArgs args)
    {
        Graphics graphics = args.Graphics;
        GraphicsState previous = graphics.Save();
        try
        {
            float size = Math.Min(themeButton.ClientSize.Width, themeButton.ClientSize.Height) * 0.55f;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.TranslateTransform((themeButton.ClientSize.Width - size) / 2, (themeButton.ClientSize.Height - size) / 2);
            graphics.ScaleTransform(size / 24, size / 24);
            using (var pen = new Pen(palette.Ink, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round })
            {
                if (!palette.IsDark)
                {
                    graphics.DrawEllipse(pen, 7.5f, 7.5f, 9, 9);
                    for (int index = 0; index < 8; index++)
                    {
                        double angle = index * Math.PI / 4;
                        float x = (float)Math.Cos(angle);
                        float y = (float)Math.Sin(angle);
                        graphics.DrawLine(pen, 12 + 7.3f * x, 12 + 7.3f * y, 12 + 10 * x, 12 + 10 * y);
                    }
                    return;
                }

                using (var moon = new GraphicsPath())
                {
                    moon.AddBezier(11, 3, 6.3f, 3.6f, 3.4f, 7.5f, 3.4f, 12);
                    moon.AddBezier(3.4f, 12, 3.4f, 16.9f, 7.4f, 21, 12.2f, 21);
                    moon.AddBezier(12.2f, 21, 16.5f, 21, 19.7f, 18.3f, 20.6f, 14.2f);
                    moon.AddBezier(20.6f, 14.2f, 13.8f, 17, 7, 10.2f, 11, 3);
                    moon.CloseFigure();
                    graphics.DrawPath(pen, moon);
                }
            }
        }
        finally { graphics.Restore(previous); }
    }

    private void ApplyControlColors(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            var label = control as PaletteLabel;
            if (label != null) label.SetPalette(palette);
            var button = control as PaletteButton;
            if (button != null) button.SetPalette(palette);
            var surface = control as Surface;
            if (surface != null) surface.SetPalette(palette);
            var scrollBar = control as GuideScrollBar;
            if (scrollBar != null) scrollBar.SetPalette(palette);
            if (control is GuideSeparator) control.BackColor = palette.Stroke;
            ApplyControlColors(control);
        }
    }

    private void SetCaption(IntPtr window)
    {
        // COLORREF stores the RGB channels in low-to-high byte order.
        int enabled = palette.IsDark ? 1 : 0;
        int caption = ColorTranslator.ToWin32(palette.Card);
        int text = ColorTranslator.ToWin32(palette.Ink);
        DwmSetWindowAttribute(window, 20, ref enabled, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
        DwmSetWindowAttribute(window, 35, ref caption, sizeof(int)); // DWMWA_CAPTION_COLOR
        DwmSetWindowAttribute(window, 36, ref text, sizeof(int)); // DWMWA_TEXT_COLOR
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr window, int attribute, ref int value, int size);

    private Control CreateHeader()
    {
        var header = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 3, Margin = new Padding(0, 0, 0, 15) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        brand.Size = new Size(72, 72);
        brand.Anchor = AnchorStyles.Left;
        brand.Margin = new Padding(0, 0, 16, 0);
        header.Controls.Add(brand, 0, 0);
        var copy = Stack(2, true);
        Label title = MakeLabel("Clash Mate");
        title.Font = titleFont;
        title.Margin = Padding.Empty;
        var subtitle = MakeLabel("按 Wi-Fi 自动关闭 Clash 系统代理", TextTone.Muted);
        subtitle.Margin = new Padding(2, 3, 0, 0);
        copy.Controls.Add(title, 0, 0);
        copy.Controls.Add(subtitle, 0, 1);
        header.Controls.Add(copy, 1, 0);
        themeButton.Margin = Padding.Empty;
        var actions = ButtonRow(guideButton, themeButton);
        actions.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        actions.Margin = new Padding(9, 7, 0, 0);
        header.Controls.Add(actions, 2, 0);
        return header;
    }

    private Control CreateStatus()
    {
        statusPanel = new Surface(2, true, true);
        var heading = MakeLabel("当前状态", TextTone.Accent);
        heading.Margin = new Padding(0, 0, 0, 5);
        status.Font = statusFont;
        status.Margin = Padding.Empty;
        statusPanel.Controls.Add(heading, 0, 0);
        statusPanel.Controls.Add(status, 0, 1);
        return statusPanel;
    }

    private void WrapStatus()
    {
        int width = statusPanel.ClientSize.Width - statusPanel.Padding.Horizontal;
        if (width > 0) status.MaximumSize = new Size(width, 0);
    }

    private void OpenGuide()
    {
        if (guideWindow != null)
        {
            guideWindow.Activate();
            return;
        }

        guideWindow = new Form
        {
            Text = "Clash Mate 显示说明书",
            AutoScaleMode = AutoScaleMode.Font, Font = Font, StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(680, 590), MinimumSize = new Size(470, 360),
            ShowInTaskbar = false, MinimizeBox = false, MaximizeBox = false, KeyPreview = true, Icon = Icon
        };
        guideWindow.HandleCreated += delegate { SetCaption(guideWindow.Handle); };
        guideWindow.FormClosed += delegate { guideWindow = null; };
        var scroll = new Panel { Size = guideWindow.ClientSize, AutoScroll = true, Padding = new Padding(24, 20, 12, 20) };
        var clip = new Panel { Dock = DockStyle.Left };
        clip.Controls.Add(scroll);
        var document = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 3, GrowStyle = TableLayoutPanelGrowStyle.AddRows, Margin = Padding.Empty
        };
        document.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 148));
        document.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 12));
        document.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        AddGuideSection(document, "Wi-Fi 读取",
            WifiAllowed, "已获得定位权限",
            WifiDenied, "定位权限不可用，请点击「定位设置」，确认「定位服务」和「让桌面应用程序访问位置」已开启");
        AddGuideSection(document, "Clash 开关控制",
            ClashAllowed, "当前运行权限允许控制 Clash",
            ClashDenied, "Clash 的运行权限高于 Clash Mate，请让两个程序都以普通权限运行，再点击「重新检查」");
        AddGuideSection(document, "当前状态",
            GuardStatus.LocationUnavailable, "定位权限已被拒绝或受限",
            GuardStatus.WifiUnavailable, "未连接 Wi-Fi，或定位已授权但仍读不到名称，请确认 Wi-Fi 已连接",
            GuardStatus.NoMatchingRule, "当前 Wi-Fi 没有对应规则",
            GuardStatus.RulePaused, "当前 Wi-Fi 的规则已暂停",
            GuardStatus.ClashNotRunning, "Clash 未运行",
            GuardStatus.ControlDenied, "Clash 开关控制权限不足",
            GuardStatus.SwitchNotFound, "无法找到唯一且可读取的系统代理开关，请打开 Clash 首页，确保「系统代理」开关可见",
            GuardStatus.CannotOperate, "已找到开关，但无法处理其状态或点击失败",
            GuardStatus.ProxyOff, "系统代理开关已关闭",
            GuardStatus.ProxyStillOn, "核验发现仍有系统代理开启",
            GuardStatus.VerificationFailed, "无法读取系统代理配置");
        scroll.Controls.Add(document);
        document.SizeChanged += delegate { FitGuideDescriptions(document); };
        // Keep the panel's native scrolling behavior and clip its standard track out of the view.
        guideWindow.Controls.Add(clip);
        var scrollBar = new GuideScrollBar(scroll, clip);
        guideWindow.Controls.Add(scrollBar);
        guideWindow.ClientSizeChanged += delegate { scroll.Size = guideWindow.ClientSize; };
        guideWindow.Shown += delegate
        {
            int termWidth = 0;
            foreach (Control entry in document.Controls)
                if (entry is PaletteLabel && document.GetColumn(entry) == 0 && document.GetColumnSpan(entry) == 1)
                    termWidth = Math.Max(termWidth, entry.GetPreferredSize(Size.Empty).Width);
            document.ColumnStyles[0].Width = termWidth;
            FitGuideDescriptions(document);
            scrollBar.Sync();
        };
        guideWindow.KeyDown += scrollBar.ScrollWithKey;
        ApplyGuideTheme();
        guideWindow.Show();
    }

    private static void FitGuideDescriptions(TableLayoutPanel document)
    {
        int width = document.ClientSize.Width - (int)(document.ColumnStyles[0].Width + document.ColumnStyles[1].Width);
        if (width <= 0) return;
        document.SuspendLayout();
        foreach (Control entry in document.Controls)
            if (document.GetColumn(entry) == 2) entry.MaximumSize = new Size(width, 0);
        document.ResumeLayout();
    }

    private void AddGuideSection(TableLayoutPanel document, string title, params string[] entries)
    {
        int row = document.RowCount++;
        var heading = MakeLabel(title);
        heading.Font = guideHeadingFont;
        heading.Margin = new Padding(0, row == 0 ? 0 : 27, 0, 20);
        document.Controls.Add(heading, 0, row);
        document.SetColumnSpan(heading, 3);
        for (int index = 0; index < entries.Length; index += 2)
        {
            if (index > 0)
            {
                var separator = new GuideSeparator();
                document.Controls.Add(separator, 0, document.RowCount++);
                document.SetColumnSpan(separator, 3);
            }

            var term = MakeLabel(entries[index]);
            term.Font = guideTermFont;
            term.Margin = Padding.Empty;
            var detail = MakeLabel(entries[index + 1], TextTone.Muted);
            detail.Font = guideDetailFont;
            detail.Margin = Padding.Empty;
            row = document.RowCount++;
            document.Controls.Add(term, 0, row);
            document.Controls.Add(detail, 2, row);
        }
    }

    private sealed class GuideSeparator : Panel
    {
        public GuideSeparator()
        {
            Dock = DockStyle.Top;
            Height = 1;
            Margin = new Padding(0, 7, 0, 7);
        }
    }

    private void ApplyGuideTheme()
    {
        guideWindow.BackColor = palette.Canvas;
        guideWindow.ForeColor = palette.Ink;
        ApplyControlColors(guideWindow);
        if (guideWindow.IsHandleCreated) SetCaption(guideWindow.Handle);
        guideWindow.Invalidate(true);
    }

    private Control CreateDiagnostics(Action openLocation, Action recheck)
    {
        var card = new Surface(1, false, true);
        var columns = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        columns.Controls.Add(Diagnostic("Wi-Fi 读取", wifiAccess, MakeButton("定位设置", openLocation)), 0, 0);
        columns.Controls.Add(Diagnostic("Clash 开关控制", controlAccess, MakeButton("重新检查", recheck)), 1, 0);
        card.Controls.Add(columns, 0, 0);
        return card;
    }

    private Control Diagnostic(string title, Label detail, Button action)
    {
        var group = Stack(3, true);
        group.Margin = new Padding(0, 0, 10, 0);
        var heading = MakeLabel(title);
        heading.Font = sectionFont;
        heading.Margin = Padding.Empty;
        detail.Margin = new Padding(0, 4, 0, 4);
        detail.MinimumSize = new Size(0, Font.Height * 2);
        detail.MaximumSize = new Size(246, 0);
        group.Controls.Add(heading, 0, 0);
        group.Controls.Add(detail, 0, 1);
        group.Controls.Add(ButtonRow(action), 0, 2);
        return group;
    }

    private Control CreateRules()
    {
        var card = new Surface(3, false, false);
        card.RowStyles[1] = new RowStyle(SizeType.Percent, 100);
        var heading = MakeLabel("Wi-Fi 规则");
        heading.Font = sectionFont;
        heading.Anchor = AnchorStyles.Left;
        heading.Margin = Padding.Empty;
        var header = new TableLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, ColumnCount = 2, Margin = Padding.Empty };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        header.Controls.Add(heading, 0, 0);
        header.Controls.Add(ButtonRow(addCurrent, addManual), 1, 0);
        card.Controls.Add(header, 0, 0);
        ruleViewport.Controls.Add(rules);
        ruleViewport.Controls.Add(empty);
        card.Controls.Add(ruleViewport, 0, 1);
        card.Controls.Add(ButtonRow(pause, rename, remove), 0, 2);
        return card;
    }

    private void DrawRule(object sender, DrawItemEventArgs args)
    {
        using (var brush = new SolidBrush(palette.Card)) args.Graphics.FillRectangle(brush, args.Bounds);
        if (args.Index < 0) return;
        var item = (NetworkItem)rules.Items[args.Index];
        bool selected = (args.State & DrawItemState.Selected) != 0;
        Rectangle row = Rectangle.Inflate(args.Bounds, -2, -2);
        if (selected)
            using (var brush = new SolidBrush(palette.Selected)) args.Graphics.FillRectangle(brush, row);
        Rectangle label = Rectangle.Inflate(row, -12, 0);
        string state = item.Paused ? "已暂停" : "已启用";
        int stateWidth = TextRenderer.MeasureText(state, args.Font).Width;
        Rectangle end = new Rectangle(label.Right - stateWidth, label.Y, stateWidth, label.Height);
        TextRenderer.DrawText(args.Graphics, state, args.Font, end, item.Paused ? palette.Muted : palette.Accent,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Right);
        label.Width -= stateWidth + 12;
        TextRenderer.DrawText(args.Graphics, RuleStore.Display(item.Key), args.Font, label, palette.Ink,
            TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
    }

    private bool IsRuleRow(Point location)
    {
        int index = rules.IndexFromPoint(location);
        return index >= 0 && rules.GetItemRectangle(index).Contains(location);
    }

    private void RegisterBackgroundClicks(Control surface)
    {
        surface.MouseDown += ClearSelectionOnClick;
        foreach (Control child in surface.Controls)
            if (child is Panel) RegisterBackgroundClicks(child);
    }

    private void ClearSelectionOnClick(object sender, MouseEventArgs args)
    {
        if (args.Button == MouseButtons.Left && rules.SelectedIndex >= 0) rules.ClearSelected();
    }

    public void ShowRules(WifiRule[] entries, string renamedFrom = null, string renamedTo = null)
    {
        canEdit = entries != null;
        rules.BeginUpdate();
        var previous = rules.SelectedItem as NetworkItem;
        string selectedKey = previous == null ? null : previous.Key;
        if (selectedKey != null && selectedKey == renamedFrom) selectedKey = renamedTo;
        rules.Items.Clear();
        if (entries != null)
        {
            int selectedIndex = -1;
            foreach (WifiRule rule in entries)
            {
                int index = rules.Items.Add(new NetworkItem(rule.Key, rule.Paused));
                if (rule.Key == selectedKey) selectedIndex = index;
            }
            rules.SelectedIndex = selectedIndex;
        }
        rules.EndUpdate();
        empty.Text = canEdit ? "尚未添加 Wi-Fi 规则" : "无法读取已保存规则";
        empty.Visible = rules.Items.Count == 0;
        rules.Visible = rules.Items.Count != 0;
        UpdateButtons();
    }

    public void ShowStatus(GuardStatus current)
    {
        status.Text = current.Message;
        ShowPermission(wifiAccess, current.WifiPermission, WifiAllowed, WifiDenied);
        ShowPermission(controlAccess, current.ControlPermission, ClashAllowed, ClashDenied);
        UpdateButtons();
    }

    private static void ShowPermission(PaletteLabel label, AccessState access, string allowed, string denied)
    {
        label.Text = access == AccessState.Allowed ? allowed : access == AccessState.Denied ? denied : "";
    }

    public void ShowLogin(bool enabled, bool available)
    {
        changingLogin = true;
        login.Checked = enabled;
        login.Enabled = available;
        changingLogin = false;
    }

    private void UpdateButtons()
    {
        addCurrent.Enabled = canEdit;
        addManual.Enabled = canEdit;
        var selected = rules.SelectedItem as NetworkItem;
        pause.Enabled = rename.Enabled = remove.Enabled = canEdit && selected != null;
        pause.Text = selected != null && selected.Paused ? "恢复规则" : "暂停规则";
    }

    public string EditNetwork(string existing)
    {
        string text = existing == null ? "" : RuleStore.EditableText(existing) ?? "";
        string input;
        using (var editor = new TextBox { Text = text, BorderStyle = BorderStyle.None })
        using (var dialog = CreateDialog(existing == null ? "添加 Wi-Fi" : "修改 Wi-Fi 名称", editor,
            "请输入完整的 Wi‑Fi 名称（区分大小写）"))
        {
            dialog.Shown += delegate { editor.SelectAll(); editor.Focus(); };
            if (dialog.ShowDialog(this) != DialogResult.OK) return null;
            input = editor.Text;
        }

        try { return RuleStore.FromText(input); }
        catch (ArgumentException error)
        {
            ShowNotice(this, "Clash Mate", error.Message, true);
            return null;
        }
    }

    public string PickNetwork(string[] networks)
    {
        using (var picker = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat
        })
        using (var dialog = CreateDialog("选择当前 Wi-Fi", picker))
        {
            foreach (string key in networks) picker.Items.Add(new NetworkItem(key));
            picker.SelectedIndex = 0;
            return dialog.ShowDialog(this) == DialogResult.OK ? ((NetworkItem)picker.SelectedItem).Key : null;
        }
    }

    private Form CreateDialog(string title, Control editor, string instruction = "Wi-Fi 名称")
    {
        var dialog = new Form
        {
            Text = title, Padding = new Padding(20, 16, 20, 16), Font = Font,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(408, 0),
            BackColor = palette.Canvas, ForeColor = palette.Ink,
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false, AutoScaleMode = AutoScaleMode.Font
        };
        dialog.HandleCreated += delegate { SetCaption(dialog.Handle); };
        var save = MakeButton("保存", null, true);
        save.DialogResult = DialogResult.OK;
        var cancel = MakeButton("取消", null);
        cancel.DialogResult = DialogResult.Cancel;
        var buttons = ButtonRow(cancel, save);
        buttons.FlowDirection = FlowDirection.RightToLeft;
        var layout = Stack(3, true);
        layout.Dock = DockStyle.Top;
        var label = MakeLabel(instruction);
        label.Margin = new Padding(0, 0, 0, 8);
        var field = new Panel
        {
            BackColor = palette.Card,
            Padding = new Padding(10, 8, 10, 8), Margin = new Padding(0, 0, 0, 16),
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Dock = DockStyle.Fill
        };
        editor.BackColor = field.BackColor;
        editor.ForeColor = palette.Ink;
        editor.AccessibleName = "Wi-Fi 名称";
        editor.Margin = Padding.Empty;
        editor.Dock = DockStyle.Top;
        field.Controls.Add(editor);
        field.Paint += delegate(object sender, PaintEventArgs args)
        {
            ControlPaint.DrawBorder(args.Graphics, field.ClientRectangle,
                editor.Focused ? palette.InputFocusBorder : palette.InputBorder, ButtonBorderStyle.Solid);
        };
        editor.GotFocus += delegate { field.Invalidate(); };
        editor.LostFocus += delegate { field.Invalidate(); };
        layout.Controls.Add(label, 0, 0);
        layout.Controls.Add(field, 0, 1);
        layout.Controls.Add(buttons, 0, 2);
        dialog.Controls.Add(layout);
        dialog.AcceptButton = save;
        dialog.CancelButton = cancel;
        return dialog;
    }

    public void ShowError(string message)
    {
        ShowNotice(this, "Clash Mate", message);
    }

    private void CreateDesktopShortcut()
    {
        try
        {
            DesktopShortcut.Create(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Application.ExecutablePath);
            ShowNotice(this, "桌面快捷方式", "桌面快捷方式已就绪，双击桌面图标即可打开 Clash Mate");
        }
        catch (Exception error) { ShowError("无法创建桌面快捷方式\n" + error.Message); }
    }

    private void ShowNotice(IWin32Window owner, string title, string message, bool primaryMessage = false)
    {
        using (var dialog = new Form
        {
            Text = title, Padding = new Padding(16), Font = Font, AutoScaleMode = AutoScaleMode.Font,
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(313, 0),
            BackColor = palette.Canvas, ForeColor = palette.Ink, FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent, MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false
        })
        {
            dialog.HandleCreated += delegate { SetCaption(dialog.Handle); };
            var layout = Stack(2, true);
            var detail = MakeLabel(message);
            if (primaryMessage) detail.Font = sectionFont;
            detail.MaximumSize = new Size(404, 0);
            detail.Margin = new Padding(0, 0, 0, 16);
            Button ok = MakeButton("确定", null, true);
            ok.DialogResult = DialogResult.OK;
            var buttons = ButtonRow(ok);
            buttons.FlowDirection = FlowDirection.RightToLeft;
            layout.Controls.Add(detail, 0, 0);
            layout.Controls.Add(buttons, 0, 1);
            dialog.Controls.Add(layout);
            dialog.AcceptButton = ok;
            dialog.CancelButton = ok;
            dialog.ShowDialog(owner);
        }
    }

    private PaletteLabel MakeLabel(string text, TextTone tone = TextTone.Normal)
    {
        var label = new PaletteLabel(text, tone);
        label.SetPalette(palette);
        return label;
    }

    private sealed class PaletteLabel : Label
    {
        public TextTone Tone;

        public PaletteLabel(string text, TextTone tone = TextTone.Normal)
        {
            Text = text;
            AutoSize = true;
            BackColor = Color.Transparent;
            Tone = tone;
        }

        public void SetPalette(WindowPalette colors)
        {
            ForeColor = Tone == TextTone.Muted ? colors.Muted : Tone == TextTone.Accent ? colors.Accent : colors.Ink;
        }
    }

    private static TableLayoutPanel Stack(int rows, bool autoSize = false)
    {
        var stack = new TableLayoutPanel
        {
            ColumnCount = 1, RowCount = rows, Dock = DockStyle.Fill, Margin = Padding.Empty,
            AutoSize = autoSize, AutoSizeMode = AutoSizeMode.GrowAndShrink
        };
        stack.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        for (int row = 0; row < rows; row++) stack.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        return stack;
    }

    private Button MakeButton(string text, Action click, bool primary = false)
    {
        var button = new PaletteButton(primary)
        {
            Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(9, 4, 9, 4), Margin = new Padding(0, 0, 7, 0),
            FlatStyle = FlatStyle.Flat, UseVisualStyleBackColor = false
        };
        button.SetPalette(palette);
        if (click != null) button.Click += delegate { click(); };
        return button;
    }

    private sealed class PaletteButton : Button
    {
        private readonly bool primary;
        private WindowPalette colors = WindowPalette.Dark;

        public PaletteButton(bool primary)
        {
            this.primary = primary;
        }

        public void SetPalette(WindowPalette palette)
        {
            colors = palette;
            ApplyColors();
        }

        protected override void OnEnabledChanged(EventArgs args)
        {
            base.OnEnabledChanged(args);
            ApplyColors();
        }

        private void ApplyColors()
        {
            bool emphasized = primary && Enabled;
            BackColor = emphasized ? colors.AccentFill : Enabled ? colors.ControlFill : colors.Card;
            ForeColor = emphasized ? colors.AccentInk : colors.Ink;
            FlatAppearance.BorderColor = emphasized ? colors.AccentFill : colors.Stroke;
            FlatAppearance.MouseOverBackColor = emphasized ? colors.AccentHover : colors.Stroke;
            FlatAppearance.MouseDownBackColor = emphasized ? colors.AccentPressed : colors.Selected;
        }

        protected override void OnPaint(PaintEventArgs args)
        {
            if (Enabled)
            {
                base.OnPaint(args);
                return;
            }
            using (var background = new SolidBrush(colors.Card)) args.Graphics.FillRectangle(background, ClientRectangle);
            using (var border = new Pen(colors.Stroke)) args.Graphics.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            TextRenderer.DrawText(args.Graphics, Text, Font, ClientRectangle, colors.Muted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    private static FlowLayoutPanel ButtonRow(params Control[] controls)
    {
        var row = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty
        };
        row.Controls.AddRange(controls);
        return row;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing && guideWindow != null) guideWindow.Dispose();
        base.Dispose(disposing);
        if (!disposing) return;
        tips.Dispose();
        if (brand.Image != null) brand.Image.Dispose();
        titleFont.Dispose();
        sectionFont.Dispose();
        statusFont.Dispose();
        guideHeadingFont.Dispose();
        guideTermFont.Dispose();
        guideDetailFont.Dispose();
    }

    private sealed class Surface : TableLayoutPanel
    {
        private readonly bool highlighted;
        private WindowPalette colors = WindowPalette.Dark;

        public Surface(int rows, bool highlighted, bool autoSize)
        {
            this.highlighted = highlighted;
            DoubleBuffered = true;
            ColumnCount = 1;
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            RowCount = rows;
            for (int row = 0; row < rows; row++) RowStyles.Add(new RowStyle(SizeType.AutoSize));
            AutoSize = autoSize;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Dock = DockStyle.Fill;
            Margin = new Padding(0, 0, 0, 12);
            Padding = new Padding(15, 11, 15, 11);
        }

        public void SetPalette(WindowPalette palette)
        {
            colors = palette;
            BackColor = highlighted ? colors.Soft : colors.Card;
        }

        protected override void OnPaintBackground(PaintEventArgs args)
        {
            using (var background = new SolidBrush(colors.Canvas)) args.Graphics.FillRectangle(background, args.ClipRectangle);
            if (Width < 2 || Height < 2) return;
            float diameter = Math.Min(Math.Min(Width - 1, Height - 1), 19 * args.Graphics.DpiX / 96f);
            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(BackColor))
            using (var pen = new Pen(colors.Stroke))
            {
                float right = Width - 1 - diameter;
                float bottom = Height - 1 - diameter;
                path.AddArc(0, 0, diameter, diameter, 180, 90);
                path.AddArc(right, 0, diameter, diameter, 270, 90);
                path.AddArc(right, bottom, diameter, diameter, 0, 90);
                path.AddArc(0, bottom, diameter, diameter, 90, 90);
                path.CloseFigure();
                var smoothing = args.Graphics.SmoothingMode;
                args.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                args.Graphics.FillPath(brush, path);
                args.Graphics.DrawPath(pen, path);
                args.Graphics.SmoothingMode = smoothing;
            }
        }
    }

    private sealed class NetworkItem
    {
        public readonly string Key;
        public readonly bool Paused;
        public NetworkItem(string key, bool paused = false) { Key = key; Paused = paused; }
        public override string ToString() { return RuleStore.Display(Key) + (Paused ? " · 已暂停" : ""); }
    }
}
