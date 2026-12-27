using System;
using System.IO;
using System.Runtime.InteropServices;

internal static class DesktopShortcut
{
    public static string Create(string desktop, string executable)
    {
        if (!Directory.Exists(desktop)) throw new DirectoryNotFoundException("找不到 Windows 桌面目录");

        dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell", true));
        try
        {
            foreach (string name in new[] { "Clash Guard.lnk", "Clash Guard (Windows).lnk" })
            {
                string path = Path.Combine(desktop, name);
                if (!File.Exists(path)) continue;
                dynamic legacy = shell.CreateShortcut(path);
                try
                {
                    if (IsAppShortcut((string)legacy.Description, (string)legacy.TargetPath, (string)legacy.Arguments))
                        Save(legacy, executable);
                }
                finally { Marshal.FinalReleaseComObject((object)legacy); }
            }

            foreach (string name in new[] { "Clash Mate.lnk", "Clash Mate (Windows).lnk" })
            {
                string path = Path.Combine(desktop, name);
                dynamic shortcut = shell.CreateShortcut(path);
                try
                {
                    if (File.Exists(path) &&
                        !IsAppShortcut((string)shortcut.Description, (string)shortcut.TargetPath, (string)shortcut.Arguments))
                        continue;

                    Save(shortcut, executable);
                    return path;
                }
                finally { Marshal.FinalReleaseComObject((object)shortcut); }
            }
            throw new IOException("桌面已存在两个同名快捷方式，请先改名后重试");
        }
        finally { Marshal.FinalReleaseComObject((object)shell); }
    }

    private static bool IsAppShortcut(string description, string target, string arguments)
    {
        if (!string.IsNullOrEmpty(arguments)) return false;
        string file = Path.GetFileName(target);
        return (description == "Clash Guard" && string.Equals(file, "ClashGuard.exe", StringComparison.OrdinalIgnoreCase)) ||
            (description == "Clash Mate" && string.Equals(file, "ClashMate.exe", StringComparison.OrdinalIgnoreCase));
    }

    private static void Save(dynamic shortcut, string executable)
    {
        shortcut.TargetPath = executable;
        shortcut.WorkingDirectory = Path.GetDirectoryName(executable);
        shortcut.IconLocation = executable + ",0";
        shortcut.Description = "Clash Mate";
        shortcut.Save();
    }
}
