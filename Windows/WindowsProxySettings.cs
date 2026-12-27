using System;
using System.Runtime.InteropServices;

internal static class WindowsProxySettings
{
    public static string VerifyOff()
    {
        var config = new ProxyConfig();
        try
        {
            if (!WinHttpGetIEProxyConfigForCurrentUser(ref config)) return GuardStatus.VerificationFailed;
            return Classify(Marshal.PtrToStringUni(config.Proxy), Marshal.PtrToStringUni(config.AutoConfigUrl), config.AutoDetect);
        }
        finally
        {
            if (config.Proxy != IntPtr.Zero) GlobalFree(config.Proxy);
            if (config.AutoConfigUrl != IntPtr.Zero) GlobalFree(config.AutoConfigUrl);
            if (config.ProxyBypass != IntPtr.Zero) GlobalFree(config.ProxyBypass);
        }
    }

    internal static string Classify(string server, string script, bool autoDetect)
    {
        if (!string.IsNullOrWhiteSpace(server) || !string.IsNullOrWhiteSpace(script)) return GuardStatus.ProxyStillOn;
        return autoDetect ? GuardStatus.AutoDetectOn : GuardStatus.ProxyOff;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProxyConfig
    {
        [MarshalAs(UnmanagedType.Bool)] public bool AutoDetect;
        public IntPtr AutoConfigUrl;
        public IntPtr Proxy;
        public IntPtr ProxyBypass;
    }

    [DllImport("winhttp.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WinHttpGetIEProxyConfigForCurrentUser(ref ProxyConfig config);

    [DllImport("kernel32.dll")]
    private static extern IntPtr GlobalFree(IntPtr memory);
}
