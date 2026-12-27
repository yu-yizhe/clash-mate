using System;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Clash Mate")]
[assembly: AssemblyProduct("Clash Mate")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

internal static class Program
{
    internal const string AppName = "Clash Mate";

    internal static string VersionLabel
    {
        get { return AppName + " v" + typeof(Program).Assembly.GetName().Version.ToString(3); }
    }

    [STAThread]
    private static void Main(string[] args)
    {
        SetProcessDPIAware();
        bool background = args.Contains("--background");
        string instance;
        using (WindowsIdentity current = WindowsIdentity.GetCurrent())
            instance = @"Local\ClashGuard-" + current.User.Value;

        bool first;
        using (var mutex = new Mutex(true, instance, out first))
        using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, instance + "-show"))
        {
            if (!first)
            {
                if (!background)
                {
                    show.Set();
                    NotifyIfOtherVersionIsRunning();
                }
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            using (var app = new TrayApplication(show, background)) Application.Run(app);
        }
    }

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetProcessDPIAware();

    private static void NotifyIfOtherVersionIsRunning()
    {
        using (Process current = Process.GetCurrentProcess())
        {
            foreach (Process other in new[] { current.ProcessName, "ClashGuard" }
                .Distinct(StringComparer.OrdinalIgnoreCase).SelectMany(Process.GetProcessesByName))
            {
                using (other)
                {
                    if (other.Id == current.Id) continue;
                    FileVersionInfo installed;
                    try
                    {
                        if (other.SessionId != current.SessionId) continue;
                        installed = other.MainModule.FileVersionInfo;
                    }
                    catch (System.ComponentModel.Win32Exception) { continue; }
                    catch (InvalidOperationException) { continue; }

                    if (installed.FileVersion == typeof(Program).Assembly.GetName().Version.ToString()) continue;
                    MessageBox.Show("旧版 Clash Guard 或另一版本的 Clash Mate 已在托盘运行，请先退出该版本，再重新打开此文件",
                        VersionLabel, MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
            }
        }
    }
}

internal sealed class TrayApplication : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    // Keep the original value name so Windows preserves its Startup Apps preference.
    private const string RunName = "ClashGuard";
    private const string AppearanceKey = @"Software\ClashGuard";
    private const string ThemeValue = "Theme";
    private readonly NotifyIcon tray;
    private readonly SettingsWindow window;
    private readonly EventWaitHandle show;
    private readonly WifiMonitor monitor;
    private readonly GuardEngine engine;
    private readonly Icon icon;
    private readonly CancellationTokenSource stopping = new CancellationTokenSource();
    private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 250 };
    private readonly Stopwatch lastCheck = new Stopwatch();
    private WifiRule[] rules;
    private GuardStatus status;
    private int recheck = 1;
    private bool checking;

    public TrayApplication(EventWaitHandle show, bool background)
    {
        this.show = show;
        try { rules = RuleStore.Load(); }
        catch (Exception error) { Trace.WriteLine(error); }

        engine = new GuardEngine(rules, WifiMonitor.Read, WifiMonitor.ReadPermission,
            ClashProcessAccess.Read, ClashVergeProxyControl.Check);
        icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        window = new SettingsWindow(EditRule, AddCurrent, RemoveRule, TogglePause, ToggleLogin, OpenLocation,
            RequestCheck, ReadLightTheme(), SaveTheme);
        window.SetAppIcon(icon ?? SystemIcons.Shield);
        window.ShowRules(rules);
        if (!background) RefreshStartupPath();
        RefreshLogin();

        var menu = new ContextMenuStrip();
        menu.Opening += delegate { BuildMenu(menu); };
        BuildMenu(menu);
        tray = new NotifyIcon
        {
            Icon = window.Icon,
            Text = Program.VersionLabel,
            ContextMenuStrip = menu,
            Visible = true
        };
        tray.DoubleClick += delegate { OpenSettings(); };

        monitor = new WifiMonitor(RequestCheck);
        SystemEvents.PowerModeChanged += PowerModeChanged;
        timer.Tick += CheckOnTick;
        timer.Start();
        if (!background) OpenSettings();
    }

    private void BuildMenu(ContextMenuStrip menu)
    {
        for (int index = menu.Items.Count - 1; index >= 0; index--)
        {
            ToolStripItem previous = menu.Items[index];
            menu.Items.RemoveAt(index);
            previous.Dispose();
        }
        menu.Items.Add(status == null ? "正在检查 Wi-Fi…" : status.Message).Enabled = false;
        menu.Items.Add("打开设置", null, delegate { OpenSettings(); });
        menu.Items.Add("打开定位设置", null, delegate { OpenLocation(); });
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("添加当前 Wi-Fi", null, delegate { AddCurrent(); }).Enabled =
            rules != null && status != null && status.Wifi.Networks.Count > 0;
        menu.Items.Add("手动添加 Wi-Fi", null, delegate { OpenSettings(); EditRule(null); }).Enabled = rules != null;
        foreach (WifiRule rule in rules ?? new WifiRule[0])
        {
            var item = new ToolStripMenuItem(RuleStore.Display(rule.Key) + (rule.Paused ? " · 已暂停" : ""));
            item.DropDownItems.Add(rule.Paused ? "恢复规则" : "暂停规则", null, delegate { TogglePause(rule.Key); });
            item.DropDownItems.Add("修改 Wi-Fi 名称", null, delegate { OpenSettings(); EditRule(rule.Key); });
            item.DropDownItems.Add("允许 Clash", null, delegate { RemoveRule(rule.Key); });
            menu.Items.Add(item);
        }
        menu.Items.Add(new ToolStripSeparator());
        var login = new ToolStripMenuItem("登录时启动") { Checked = window.LoginEnabled, Enabled = window.LoginAvailable };
        login.Click += delegate { ToggleLogin(!window.LoginEnabled); };
        menu.Items.Add(login);
        menu.Items.Add("退出 Clash Mate", null, delegate { ExitThread(); });
    }

    private void OpenSettings()
    {
        if (window.WindowState == FormWindowState.Minimized) window.WindowState = FormWindowState.Normal;
        window.Show();
        window.Activate();
        RequestCheck();
    }

    private void PowerModeChanged(object sender, PowerModeChangedEventArgs args)
    {
        if (args.Mode == PowerModes.Resume) RequestCheck();
    }

    private void RequestCheck() { Interlocked.Exchange(ref recheck, 1); }

    private async void CheckOnTick(object sender, EventArgs args)
    {
        if (show.WaitOne(0)) OpenSettings();
        if (checking || (Interlocked.Exchange(ref recheck, 0) == 0 && lastCheck.ElapsedMilliseconds < 2000)) return;
        checking = true;
        CancellationToken token = stopping.Token;
        try
        {
            status = await Task.Run(() => engine.Check(token));
            if (!token.IsCancellationRequested) ShowStatus();
        }
        catch (Exception error)
        {
            Trace.WriteLine(error);
            if (!token.IsCancellationRequested)
            {
                status = new GuardStatus(new WifiSnapshot(), "检查失败，Clash Mate 会自动重试",
                    AccessState.Unknown, AccessState.Unknown);
                ShowStatus();
            }
        }
        finally
        {
            checking = false;
            lastCheck.Restart();
        }
    }

    private void ShowStatus()
    {
        window.ShowStatus(status);
        const int tooltipLimit = 63;
        string text = status.Message;
        if (text.Length > tooltipLimit)
        {
            int length = char.IsHighSurrogate(text[tooltipLimit - 2]) ? tooltipLimit - 2 : tooltipLimit - 1;
            text = text.Substring(0, length) + "…";
        }
        tray.Text = text;
    }

    private void AddCurrent()
    {
        if (rules == null) return;
        string[] connected = WifiMonitor.Read().Networks.ToArray();
        if (connected.Length == 0) return;
        if (connected.Length > 1) OpenSettings();
        string current = connected.Length == 1 ? connected[0] : window.PickNetwork(connected);
        if (current != null && !rules.Any(rule => rule.Key == current)) Save(rules.Concat(new[] { new WifiRule(current) }).ToArray());
    }

    private void EditRule(string selected)
    {
        if (rules == null) return;
        string key = window.EditNetwork(selected);
        if (key == null || key == selected) return;
        if (rules.Any(rule => rule.Key == key))
        {
            window.ShowError("此 Wi-Fi 规则已经存在");
            return;
        }
        WifiRule[] updated = selected == null
            ? rules.Concat(new[] { new WifiRule(key) }).ToArray()
            : rules.Select(rule => rule.Key == selected ? new WifiRule(key, rule.Paused) : rule).ToArray();
        Save(updated, selected, key);
    }

    private void RemoveRule(string selected)
    {
        if (rules != null) Save(rules.Where(rule => rule.Key != selected).ToArray());
    }

    private void TogglePause(string selected)
    {
        if (rules != null)
            Save(rules.Select(rule => rule.Key == selected ? new WifiRule(rule.Key, !rule.Paused) : rule).ToArray());
    }

    private void Save(WifiRule[] updated, string renamedFrom = null, string renamedTo = null)
    {
        try { RuleStore.Save(updated); }
        catch (Exception error)
        {
            window.ShowError("无法保存 Wi-Fi 规则\n" + error.Message);
            return;
        }
        rules = updated;
        engine.SetRules(updated);
        window.ShowRules(updated, renamedFrom, renamedTo);
        RequestCheck();
    }

    private void RefreshLogin()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                window.ShowLogin(key != null && key.GetValue(RunName) != null, true);
        }
        catch (Exception error)
        {
            Trace.WriteLine(error);
            window.ShowLogin(false, false);
        }
    }

    private static string StartupCommand
    {
        get { return "\"" + Application.ExecutablePath + "\" --background"; }
    }

    private static void RefreshStartupPath()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (key != null) UpdateRegisteredStartupPath(key);
            }
        }
        catch (Exception error) { Trace.WriteLine(error); }
    }

    internal static void UpdateRegisteredStartupPath(RegistryKey key)
    {
        string command = key.GetValue(RunName) as string;
        if (command == null || !command.StartsWith("\"", StringComparison.Ordinal) ||
            string.Equals(command, StartupCommand, StringComparison.OrdinalIgnoreCase)) return;
        if (command.EndsWith("\\ClashGuard.exe\" --background", StringComparison.OrdinalIgnoreCase) ||
            command.EndsWith("\\ClashMate.exe\" --background", StringComparison.OrdinalIgnoreCase))
            key.SetValue(RunName, StartupCommand, RegistryValueKind.String);
    }

    private static bool ReadLightTheme()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(AppearanceKey))
                return key != null && (string)key.GetValue(ThemeValue, "") == "light";
        }
        catch (Exception error)
        {
            Trace.WriteLine(error);
            return false;
        }
    }

    private static void SaveTheme(bool light)
    {
        using (RegistryKey key = Registry.CurrentUser.CreateSubKey(AppearanceKey))
            key.SetValue(ThemeValue, light ? "light" : "dark", RegistryValueKind.String);
    }

    private void ToggleLogin(bool enabled)
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled) key.SetValue(RunName, StartupCommand, RegistryValueKind.String);
                else key.DeleteValue(RunName, false);
            }
        }
        catch (Exception error) { window.ShowError("无法更改登录启动\n" + error.Message); }
        RefreshLogin();
    }

    private void OpenLocation()
    {
        try { Process.Start(new ProcessStartInfo("ms-settings:privacy-location") { UseShellExecute = true }); }
        catch (Exception error) { window.ShowError("无法打开 Windows 定位设置\n" + error.Message); }
    }

    protected override void ExitThreadCore()
    {
        stopping.Cancel();
        timer.Stop();
        tray.Visible = false;
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            SystemEvents.PowerModeChanged -= PowerModeChanged;
            timer.Dispose();
            monitor.Dispose();
            ContextMenuStrip menu = tray.ContextMenuStrip;
            tray.Dispose();
            menu.Dispose();
            window.Dispose();
            if (icon != null) icon.Dispose();
            stopping.Dispose();
        }
        base.Dispose(disposing);
    }
}
