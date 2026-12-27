using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

internal sealed class ClashProcessAccess
{
    public readonly bool Running;
    public readonly AccessState Permission;

    public ClashProcessAccess(bool running, AccessState permission)
    {
        Running = running;
        Permission = permission;
    }

    private static readonly int? OwnIntegrity = ReadIntegrity(GetCurrentProcess());

    public static ClashProcessAccess Read()
    {
        int session;
        using (Process current = Process.GetCurrentProcess()) session = current.SessionId;
        bool running = false;
        bool allowed = false;
        bool denied = false;
        bool unknown = false;
        foreach (Process process in Process.GetProcessesByName("clash-verge"))
        {
            using (process)
            {
                try
                {
                    if (process.SessionId != session) continue;
                    running = true;
                    AccessState access = Compare(process.Id);
                    allowed |= access == AccessState.Allowed;
                    denied |= access == AccessState.Denied;
                    unknown |= access == AccessState.Unknown;
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
            }
        }

        AccessState permission = AccessState.Unknown;
        if (!unknown && allowed != denied) permission = allowed ? AccessState.Allowed : AccessState.Denied;
        return new ClashProcessAccess(running, permission);
    }

    public static AccessState Compare(int processId)
    {
        if (!OwnIntegrity.HasValue) return AccessState.Unknown;
        const uint queryLimitedInformation = 0x1000;
        IntPtr handle = OpenProcess(queryLimitedInformation, false, processId);
        if (handle == IntPtr.Zero) return AccessState.Unknown;
        try
        {
            int? integrity = ReadIntegrity(handle);
            if (!integrity.HasValue) return AccessState.Unknown;
            return integrity.Value > OwnIntegrity.Value ? AccessState.Denied : AccessState.Allowed;
        }
        finally { CloseHandle(handle); }
    }

    private static int? ReadIntegrity(IntPtr process)
    {
        const uint tokenQuery = 0x0008;
        const int tokenIntegrityLevel = 25;
        IntPtr token;
        if (!OpenProcessToken(process, tokenQuery, out token)) return null;
        try
        {
            int size;
            GetTokenInformation(token, tokenIntegrityLevel, IntPtr.Zero, 0, out size);
            if (size <= 0) return null;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                if (!GetTokenInformation(token, tokenIntegrityLevel, buffer, size, out size)) return null;
                // TOKEN_MANDATORY_LABEL starts with a SID pointer. Its final RID stores the integrity level.
                IntPtr sid = Marshal.ReadIntPtr(buffer);
                byte count = Marshal.ReadByte(GetSidSubAuthorityCount(sid));
                return count == 0 ? (int?)null : Marshal.ReadInt32(GetSidSubAuthority(sid, (uint)(count - 1)));
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }
        finally { CloseHandle(token); }
    }

    [DllImport("kernel32.dll")] private static extern IntPtr GetCurrentProcess();
    [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, int processId);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
    [DllImport("advapi32.dll")] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
    [DllImport("advapi32.dll")] private static extern bool GetTokenInformation(IntPtr token, int type, IntPtr data, int length, out int size);
    [DllImport("advapi32.dll")] private static extern IntPtr GetSidSubAuthorityCount(IntPtr sid);
    [DllImport("advapi32.dll")] private static extern IntPtr GetSidSubAuthority(IntPtr sid, uint index);
}
