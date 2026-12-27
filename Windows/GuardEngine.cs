using System;
using System.Linq;
using System.Threading;

internal sealed class GuardStatus
{
    public const string LocationUnavailable = "定位权限不可用";
    public const string WifiUnavailable = "无法读取 Wi-Fi 名称";
    public const string NoMatchingRule = "未匹配到自动关闭规则";
    public const string RulePaused = "自动关闭规则已暂停";
    public const string ClashNotRunning = "Clash 未运行";
    public const string ControlDenied = "控制权限不足";
    public const string SwitchNotFound = "找不到系统代理开关";
    public const string CannotOperate = "未能操作系统代理开关";
    public const string AwaitingConfirmation = "已请求关闭，等待确认";
    public const string ProxyOff = "系统代理已关闭";
    public const string ProxyStillOn = "系统代理仍开启";
    public const string AutoDetectOn = "代理自动检测仍开启";
    public const string VerificationFailed = "核验失败";
    public const string Rechecking = "Wi-Fi 或规则已变化，正在重新检查";

    public readonly WifiSnapshot Wifi;
    public readonly string Message;
    public readonly AccessState WifiPermission;
    public readonly AccessState ControlPermission;

    public GuardStatus(WifiSnapshot wifi, string message, AccessState wifiPermission, AccessState controlPermission)
    {
        Wifi = wifi;
        Message = message;
        WifiPermission = wifiPermission;
        ControlPermission = controlPermission;
    }
}

internal sealed class GuardEngine
{
    private readonly Func<WifiSnapshot> readWifi;
    private readonly Func<AccessState> readWifiPermission;
    private readonly Func<ClashProcessAccess> readClashAccess;
    private readonly Func<Func<bool>, string> checkProxy;
    private volatile WifiRule[] rules;

    public GuardEngine(WifiRule[] rules, Func<WifiSnapshot> readWifi, Func<AccessState> readWifiPermission,
        Func<ClashProcessAccess> readClashAccess, Func<Func<bool>, string> checkProxy)
    {
        this.rules = rules;
        this.readWifi = readWifi;
        this.readWifiPermission = readWifiPermission;
        this.readClashAccess = readClashAccess;
        this.checkProxy = checkProxy;
    }

    public void SetRules(WifiRule[] updatedRules) { rules = updatedRules; }

    public GuardStatus Check(CancellationToken stopping)
    {
        WifiRule[] currentRules = rules;
        WifiSnapshot wifi = readWifi();
        if (stopping.IsCancellationRequested) return new GuardStatus(wifi, "正在退出", AccessState.Unknown, AccessState.Unknown);
        AccessState location = GetWifiPermission(wifi);
        ClashProcessAccess clash = readClashAccess();
        WifiSnapshot original = wifi;
        string message = CheckRules(currentRules, ref wifi, location, clash, stopping);
        AccessState controlPermission = clash.Running ? clash.Permission : AccessState.Allowed;
        return new GuardStatus(wifi, message,
            ReferenceEquals(wifi, original) ? location : GetWifiPermission(wifi), controlPermission);
    }

    private AccessState GetWifiPermission(WifiSnapshot wifi)
    {
        if (wifi.Networks.Count > 0) return AccessState.Allowed;
        if (wifi.AccessDenied) return AccessState.Denied;
        return readWifiPermission();
    }

    private string CheckRules(WifiRule[] currentRules, ref WifiSnapshot wifi, AccessState location,
        ClashProcessAccess clash, CancellationToken stopping)
    {
        if (currentRules == null) return "无法读取已保存规则，自动关闭功能已暂停";
        if (wifi.Networks.Count == 0)
        {
            if (location == AccessState.Denied) return GuardStatus.LocationUnavailable;
            if (wifi.Error != 0) return GuardStatus.WifiUnavailable + "（Windows 错误 " + wifi.Error + "）";
            return GuardStatus.WifiUnavailable;
        }

        WifiSnapshot latest = wifi;
        WifiRule match = currentRules.FirstOrDefault(rule => !rule.Paused && latest.Networks.Contains(rule.Key));
        if (match == null)
        {
            WifiRule paused = currentRules.FirstOrDefault(rule => rule.Paused && latest.Networks.Contains(rule.Key));
            if (paused != null) return RuleStore.Display(paused.Key) + " · " + GuardStatus.RulePaused;
            return string.Join("、", latest.Networks.Select(RuleStore.Display)) + " · " + GuardStatus.NoMatchingRule;
        }

        string prefix = RuleStore.Display(match.Key) + " · ";
        if (!clash.Running) return prefix + GuardStatus.ClashNotRunning;
        if (clash.Permission == AccessState.Denied) return prefix + GuardStatus.ControlDenied;

        Func<bool> stillMatches = delegate
        {
            if (stopping.IsCancellationRequested || currentRules != rules) return false;
            latest = readWifi();
            return latest.Networks.Contains(match.Key) && currentRules == rules && !stopping.IsCancellationRequested;
        };
        string result = checkProxy(stillMatches);
        bool matched = stillMatches();
        wifi = latest;
        return matched ? prefix + result : GuardStatus.Rechecking;
    }
}
