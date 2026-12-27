using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;

internal static class ClashVergeProxyControl
{
    private static readonly string[] Labels = { "系统代理", "系統代理", "System Proxy" };
    private static readonly string[] TunLabels = { "TUN 模式", "TUN模式", "虚拟网卡模式", "虛擬網卡模式", "Tun Mode" };
    // WebView2 exposes ARIA switches as Buttons, while other versions can expose CheckBoxes.
    private static readonly Condition ToggleControls = new PropertyCondition(AutomationElement.IsTogglePatternAvailableProperty, true);
    private static readonly Condition TextElements = new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text);

    public static string Check(Func<bool> stillMatches)
    {
        bool found = false;
        bool requested = false;
        try
        {
            string detail;
            TogglePattern proxy = FindProxy(out detail);
            if (proxy == null) return detail;
            found = true;

            ToggleState initial = proxy.Current.ToggleState;
            if (initial == ToggleState.Off) return WindowsProxySettings.VerifyOff();
            if (initial != ToggleState.On) return GuardStatus.CannotOperate;
            if (!stillMatches()) return GuardStatus.Rechecking;
            if (proxy.Current.ToggleState != ToggleState.On) return GuardStatus.Rechecking;

            proxy.Toggle();
            requested = true;
            string verification = null;
            for (int attempt = 0; attempt < 3; attempt++)
            {
                // Clash may replace the WebView element before applying the OS settings.
                Thread.Sleep(400);
                if (!stillMatches()) return GuardStatus.Rechecking;
                proxy = FindProxy(out detail);
                if (proxy != null && proxy.Current.ToggleState == ToggleState.Off)
                {
                    verification = WindowsProxySettings.VerifyOff();
                    if (verification == GuardStatus.ProxyOff) break;
                }
                else verification = null;
            }
            return verification ?? GuardStatus.AwaitingConfirmation;
        }
        catch (Exception error)
        {
            if (!(error is UnauthorizedAccessException || error is ElementNotAvailableException ||
                error is InvalidOperationException || error is COMException)) throw;
            if (requested) return GuardStatus.AwaitingConfirmation;
            if (ClashProcessAccess.Read().Permission == AccessState.Denied) return GuardStatus.ControlDenied;
            return found ? GuardStatus.CannotOperate : GuardStatus.SwitchNotFound;
        }
    }

    private static TogglePattern FindProxy(out string detail)
    {
        var candidates = new HashSet<AutomationElement>();
        bool running = false;
        bool higherPrivilege = false;
        bool eligibleProcess = false;
        int session;
        using (Process current = Process.GetCurrentProcess()) session = current.SessionId;
        foreach (Process process in Process.GetProcessesByName("clash-verge"))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId != session) continue;
                    running = true;
                    if (ClashProcessAccess.Compare(process.Id) == AccessState.Denied)
                    {
                        higherPrivilege = true;
                        continue;
                    }
                    eligibleProcess = true;
                    foreach (IntPtr window in FindAppWindows(process.Id))
                    {
                        FindInWindow(AutomationElement.FromHandle(window), candidates);
                    }
                }
                catch (InvalidOperationException) { continue; }
            }
        }
        if (candidates.Count == 1)
        {
            foreach (AutomationElement element in candidates)
            {
                object pattern;
                if (element.Current.IsEnabled && element.TryGetCurrentPattern(TogglePattern.Pattern, out pattern))
                {
                    detail = null;
                    return (TogglePattern)pattern;
                }
            }
        }
        if (!running) detail = GuardStatus.ClashNotRunning;
        else if (higherPrivilege && !eligibleProcess) detail = GuardStatus.ControlDenied;
        else detail = GuardStatus.SwitchNotFound;
        return null;
    }

    private static List<IntPtr> FindAppWindows(int processId)
    {
        var matches = new List<IntPtr>();
        var title = new StringBuilder(80);
        // MainWindowHandle can resolve to a Tauri helper window with no page content.
        EnumWindows(delegate(IntPtr window, IntPtr unused)
        {
            uint owner;
            GetWindowThreadProcessId(window, out owner);
            if (owner != (uint)processId || !IsWindowVisible(window)) return true;
            if (GetWindowText(window, title, title.Capacity) == 0) return true;
            string name = title.ToString();
            if (name.Equals("Clash Verge", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("Clash Verge Rev", StringComparison.OrdinalIgnoreCase))
                matches.Add(window);
            return true;
        }, IntPtr.Zero);
        return matches;
    }

    [return: MarshalAs(UnmanagedType.Bool)]
    private delegate bool WindowCallback(IntPtr window, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(WindowCallback callback, IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr window, StringBuilder title, int capacity);

    private static void FindInWindow(AutomationElement root, HashSet<AutomationElement> candidates)
    {
        var controls = root.FindAll(TreeScope.Descendants, ToggleControls);
        var textElements = root.FindAll(TreeScope.Descendants, TextElements);
        foreach (AutomationElement control in controls)
            if (Matches(control.Current.Name, Labels)) candidates.Add(control);

        var labels = new List<AutomationElement>();
        foreach (AutomationElement label in textElements)
        {
            if (!Matches(label.Current.Name, Labels)) continue;
            labels.Add(label);
            FindAlignedControl(label, controls, textElements, candidates);
        }
        if (candidates.Count != 0) return;

        foreach (AutomationElement label in labels)
        {
            AutomationElement control = FindInRow(root, label);
            if (control != null) candidates.Add(control);
        }
    }

    private static AutomationElement FindInRow(AutomationElement root, AutomationElement label)
    {
        AutomationElement row = label;
        for (int level = 0; level < 3; level++)
        {
            row = TreeWalker.RawViewWalker.GetParent(row);
            if (row == null || row.Equals(root)) break;
            var rowControls = row.FindAll(TreeScope.Descendants, ToggleControls);
            if (rowControls.Count > 1) break;
            if (rowControls.Count == 0) continue;
            if (!ContainsTunLabel(row) && IsPossibleProxy(rowControls[0]))
                return rowControls[0];
            break;
        }
        return null;
    }

    private static void FindAlignedControl(AutomationElement label, AutomationElementCollection controls,
        AutomationElementCollection textElements, HashSet<AutomationElement> candidates)
    {
        // WebView can omit layout containers from the accessibility tree.
        Rect labelBounds = label.Current.BoundingRectangle;
        foreach (AutomationElement text in textElements)
        {
            if (Matches(text.Current.Name, TunLabels) && SameLine(labelBounds, text.Current.BoundingRectangle)) return;
        }
        foreach (AutomationElement control in controls)
        {
            Rect bounds = control.Current.BoundingRectangle;
            if (SameLine(labelBounds, bounds) && bounds.Left >= labelBounds.Right && IsPossibleProxy(control))
                candidates.Add(control);
        }
    }

    private static bool IsPossibleProxy(AutomationElement control)
    {
        string name = control.Current.Name;
        return string.IsNullOrWhiteSpace(name) || Matches(name, Labels);
    }

    private static bool SameLine(Rect label, Rect control)
    {
        if (label.IsEmpty || control.IsEmpty || label.Height <= 0 || control.Height <= 0) return false;
        double labelCenter = label.Top + label.Height / 2;
        double controlCenter = control.Top + control.Height / 2;
        return Math.Abs(labelCenter - controlCenter) <= Math.Min(label.Height, control.Height) / 2;
    }

    private static bool ContainsTunLabel(AutomationElement row)
    {
        foreach (AutomationElement text in row.FindAll(TreeScope.Descendants, TextElements))
            if (Matches(text.Current.Name, TunLabels)) return true;
        return false;
    }

    private static bool Matches(string name, string[] labels)
    {
        foreach (string label in labels)
            if (string.Equals(name, label, StringComparison.OrdinalIgnoreCase)) return true;
        return false;
    }
}
