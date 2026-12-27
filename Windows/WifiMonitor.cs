using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.InteropServices;

internal sealed class WifiSnapshot
{
    public readonly List<string> Networks = new List<string>();
    public bool AccessDenied;
    public uint Error;
}

internal sealed class WifiMonitor : IDisposable
{
    private static readonly Type CapabilityType = Type.GetType(
        "Windows.Security.Authorization.AppCapabilityAccess.AppCapability, Windows.Security.Authorization.AppCapabilityAccess, ContentType=WindowsRuntime",
        false);
    private const uint Acm = 8;
    private const uint AccessDenied = 5;
    private const uint InvalidState = 5023;
    private const int CurrentConnection = 7;
    private readonly IntPtr notifications;
    private readonly NotificationCallback callback;

    public WifiMonitor(Action changed)
    {
        callback = delegate(ref Notification notification, IntPtr context)
        {
            if (notification.Source != Acm) return;
            switch (notification.Code)
            {
                case 10: // Connection complete
                case 13: // Interface arrival
                case 14: // Interface removal
                case 20: // Disconnecting
                case 21: // Disconnected
                    changed();
                    break;
            }
        };
        uint version;
        if (WlanOpenHandle(2, IntPtr.Zero, out version, out notifications) == 0)
        {
            uint previous;
            WlanRegisterNotification(notifications, Acm, true, callback, IntPtr.Zero, IntPtr.Zero, out previous);
        }
    }

    public static WifiSnapshot Read()
    {
        var result = new WifiSnapshot();
        IntPtr handle;
        uint version;
        uint error = WlanOpenHandle(2, IntPtr.Zero, out version, out handle);
        if (error != 0)
        {
            ReportError(result, error);
            return result;
        }

        IntPtr list = IntPtr.Zero;
        try
        {
            error = WlanEnumInterfaces(handle, IntPtr.Zero, out list);
            if (error != 0)
            {
                ReportError(result, error);
                return result;
            }

            int count = Marshal.ReadInt32(list);
            int entrySize = Marshal.SizeOf(typeof(InterfaceInfo));
            for (int index = 0; index < count; index++)
            {
                var entry = (InterfaceInfo)Marshal.PtrToStructure(
                    IntPtr.Add(list, 8 + index * entrySize), typeof(InterfaceInfo));
                if (entry.State == 1) ReadConnection(handle, entry.Id, result);
            }
            return result;
        }
        finally
        {
            if (list != IntPtr.Zero) WlanFreeMemory(list);
            WlanCloseHandle(handle, IntPtr.Zero);
        }
    }

    public static AccessState ReadPermission()
    {
        if (CapabilityType == null) return AccessState.Unknown;
        try
        {
            // The capability can be checked even when Wi-Fi is disconnected, without requesting location.
            object capability = CapabilityType.GetMethod("Create", new[] { typeof(string) })
                .Invoke(null, new object[] { "wiFiControl" });
            object access = CapabilityType.GetMethod("CheckAccess").Invoke(capability, null);
            switch (access.ToString())
            {
                case "Allowed": return AccessState.Allowed;
                case "DeniedBySystem":
                case "DeniedByUser": return AccessState.Denied;
                default: return AccessState.Unknown;
            }
        }
        catch (TargetInvocationException) { return AccessState.Unknown; }
        catch (COMException) { return AccessState.Unknown; }
    }

    private static void ReadConnection(IntPtr handle, Guid id, WifiSnapshot result)
    {
        IntPtr data;
        uint size;
        uint error = WlanQueryInterface(handle, ref id, CurrentConnection, IntPtr.Zero, out size, out data, IntPtr.Zero);
        if (error != 0)
        {
            if (error != InvalidState) ReportError(result, error);
            return;
        }

        try
        {
            // WLAN_CONNECTION_ATTRIBUTES begins with state, mode, WCHAR[256], then DOT11_SSID.
            const int ssidOffset = 8 + 256 * 2;
            if (size < ssidOffset + 4 || Marshal.ReadInt32(data) != 1) return;
            int length = Marshal.ReadInt32(data, ssidOffset);
            if (length < 1 || length > 32 || size < ssidOffset + 4 + length) return;

            var bytes = new byte[length];
            Marshal.Copy(IntPtr.Add(data, ssidOffset + 4), bytes, 0, length);
            string key = Convert.ToBase64String(bytes);
            if (!result.Networks.Contains(key)) result.Networks.Add(key);
        }
        finally { WlanFreeMemory(data); }
    }

    private static void ReportError(WifiSnapshot result, uint error)
    {
        if (error == AccessDenied) result.AccessDenied = true;
        else result.Error = error;
    }

    public void Dispose()
    {
        if (notifications != IntPtr.Zero) WlanCloseHandle(notifications, IntPtr.Zero);
        GC.KeepAlive(callback);
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct InterfaceInfo
    {
        public Guid Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Description;
        public int State;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Notification
    {
        public uint Source;
        public uint Code;
        public Guid InterfaceId;
        public uint DataSize;
        public IntPtr Data;
    }

    private delegate void NotificationCallback(ref Notification data, IntPtr context);

    [DllImport("wlanapi.dll")] private static extern uint WlanOpenHandle(uint version, IntPtr reserved, out uint negotiated, out IntPtr handle);
    [DllImport("wlanapi.dll")] private static extern uint WlanCloseHandle(IntPtr handle, IntPtr reserved);
    [DllImport("wlanapi.dll")] private static extern uint WlanEnumInterfaces(IntPtr handle, IntPtr reserved, out IntPtr list);
    [DllImport("wlanapi.dll")] private static extern uint WlanQueryInterface(IntPtr handle, ref Guid id, int opcode, IntPtr reserved, out uint size, out IntPtr data, IntPtr opcodeType);
    [DllImport("wlanapi.dll")] private static extern void WlanFreeMemory(IntPtr memory);
    [DllImport("wlanapi.dll")] private static extern uint WlanRegisterNotification(IntPtr handle, uint source, [MarshalAs(UnmanagedType.Bool)] bool ignoreDuplicate, NotificationCallback callback, IntPtr context, IntPtr reserved, out uint previousSource);
}
