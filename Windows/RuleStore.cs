using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

internal sealed class WifiRule
{
    public readonly string Key;
    public readonly bool Paused;

    public WifiRule(string key, bool paused = false)
    {
        Key = key;
        Paused = paused;
    }
}

internal static class RuleStore
{
    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false, true);
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClashGuard", "settings.json");
    private static readonly DataContractJsonSerializer Serializer = new DataContractJsonSerializer(typeof(Settings));

    [DataContract]
    private sealed class Settings
    {
        [DataMember(Name = "blockedSsids", IsRequired = true)] public string[] Rules;
        [DataMember(Name = "pausedSsids", EmitDefaultValue = false)] public string[] Paused;
    }

    public static WifiRule[] Load()
    {
        try
        {
            using (Stream stream = File.OpenRead(FilePath))
            {
                var config = (Settings)Serializer.ReadObject(stream);
                if (config == null || config.Rules == null) throw new InvalidDataException("规则文件缺少 Wi-Fi 列表");
                var unique = new HashSet<string>(StringComparer.Ordinal);
                foreach (string rule in config.Rules)
                {
                    if (rule == null) throw new InvalidDataException("规则文件包含空值");
                    byte[] bytes = Convert.FromBase64String(rule);
                    if (bytes.Length < 1 || bytes.Length > 32 || rule != Convert.ToBase64String(bytes) || !unique.Add(rule))
                        throw new InvalidDataException("规则文件包含无效或重复的 Wi-Fi 名称");
                }
                var paused = new HashSet<string>(config.Paused ?? new string[0], StringComparer.Ordinal);
                return config.Rules.Select(key => new WifiRule(key, paused.Contains(key))).ToArray();
            }
        }
        catch (FileNotFoundException) { return new WifiRule[0]; }
        catch (DirectoryNotFoundException) { return new WifiRule[0]; }
    }

    public static void Save(WifiRule[] rules)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
        string temporary = FilePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                Serializer.WriteObject(stream, new Settings
                {
                    Rules = rules.Select(rule => rule.Key).ToArray(),
                    Paused = rules.Where(rule => rule.Paused).Select(rule => rule.Key).ToArray()
                });
                stream.Flush(true);
            }
            if (File.Exists(FilePath)) File.Replace(temporary, FilePath, null);
            else File.Move(temporary, FilePath);
        }
        finally { File.Delete(temporary); }
    }

    public static string FromText(string text)
    {
        if (string.IsNullOrEmpty(text)) throw new ArgumentException("请输入 Wi‑Fi 名称");
        byte[] bytes;
        try { bytes = Utf8.GetBytes(text); }
        catch (EncoderFallbackException error) { throw new ArgumentException("Wi‑Fi 名称包含无效字符", error); }
        if (bytes.Length > 32) throw new ArgumentException("Wi‑Fi 名称过长，最多 32 字节");
        return Convert.ToBase64String(bytes);
    }

    public static string EditableText(string key)
    {
        try
        {
            string text = Utf8.GetString(Convert.FromBase64String(key));
            foreach (char character in text)
                if (char.IsControl(character)) return null;
            return text;
        }
        catch (DecoderFallbackException) { return null; }
    }

    public static string Display(string key)
    {
        return EditableText(key) ?? "[" + BitConverter.ToString(Convert.FromBase64String(key)) + "]";
    }
}
