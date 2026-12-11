using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Win32;

namespace Attention.Core;

/// <summary>Ilova ma'lumotlari saqlanadigan joylar (%AppData%\Attention).</summary>
internal static class AppPaths
{
    /// <summary>
    /// Portable rejim: exe yonida "Data" papkasi bo'lsa, barcha ma'lumotlar o'sha yerda saqlanadi.
    /// Aks holda — %AppData%\Attention.
    /// </summary>
    public static readonly string Root = ResolveRoot();

    private static string ResolveRoot()
    {
        var portable = Path.Combine(AppContext.BaseDirectory, "Data");
        return Directory.Exists(portable)
            ? portable
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Attention");
    }

    public static string Settings => Path.Combine(Root, "settings.json");
    public static string Session => Path.Combine(Root, "telegram.session");
    public static string UpdatesState => Path.Combine(Root, "updates.state");
    public static string History => Path.Combine(Root, "history.json");
    public static string Logs => Path.Combine(Root, "logs");

    public static void Ensure()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(Logs);
    }

    /// <summary>Faylni avval vaqtinchalik faylga yozib, keyin atomik almashtiradi.</summary>
    public static void WriteAtomic(string path, string content)
    {
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, content, Encoding.UTF8);
        File.Move(tmp, path, overwrite: true);
    }

    public static void TryDelete(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch (Exception ex) { AppLog.Error(ex, "Delete " + path); }
    }
}

/// <summary>Oddiy, thread-safe fayl logger (kunlik fayllar, 7 kun saqlanadi).</summary>
internal static class AppLog
{
    private static readonly object Sync = new();

    public static void Info(string message) => Write("INF", message);
    public static void Warn(string message) => Write("WRN", message);
    public static void Error(Exception ex, string? context = null) =>
        Write("ERR", (context is null ? "" : context + ": ") + ex);

    public static void Write(string level, string message)
    {
        try
        {
            lock (Sync)
            {
                Directory.CreateDirectory(AppPaths.Logs);
                File.AppendAllText(Path.Combine(AppPaths.Logs, $"{DateTime.Now:yyyy-MM-dd}.log"),
                    $"{DateTime.Now:HH:mm:ss.fff} [{level}] {message}{Environment.NewLine}");
            }
        }
        catch { /* log yozilmasa ham ilova ishlashda davom etadi */ }
    }

    public static void Cleanup()
    {
        try
        {
            foreach (var f in Directory.EnumerateFiles(AppPaths.Logs, "*.log"))
                if (File.GetLastWriteTime(f) < DateTime.Now.AddDays(-7)) File.Delete(f);
        }
        catch { }
    }
}

/// <summary>Foydalanuvchi sozlamalari. API Hash DPAPI bilan shifrlangan holda saqlanadi.</summary>
internal sealed class AppSettings
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Attention.Telegram.v1");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public int ApiId { get; set; }
    public string? ApiHashProtected { get; set; }
    public string? Phone { get; set; }

    public bool StartWithWindows { get; set; } = true;
    public bool PlaySound { get; set; } = true;
    /// <summary>Majburiy rejim: karta foydalanuvchi yopmaguncha ekranda qoladi.</summary>
    public bool ForceMode { get; set; }
    public bool Paused { get; set; }
    public bool NotifyMentions { get; set; } = true;
    public bool NotifyReplies { get; set; } = true;
    public int CardSeconds { get; set; } = 12;
    public int MaxCards { get; set; } = 4;

    [JsonIgnore]
    public string? ApiHash
    {
        get
        {
            if (string.IsNullOrEmpty(ApiHashProtected)) return null;
            try
            {
                var raw = ProtectedData.Unprotect(Convert.FromBase64String(ApiHashProtected), Entropy, DataProtectionScope.CurrentUser);
                return Encoding.UTF8.GetString(raw);
            }
            catch (Exception ex) { AppLog.Error(ex, "ApiHash decrypt"); return null; }
        }
        set
        {
            ApiHashProtected = string.IsNullOrWhiteSpace(value)
                ? null
                : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(value.Trim()), Entropy, DataProtectionScope.CurrentUser));
        }
    }

    [JsonIgnore]
    public bool IsConfigured => ApiId > 0 && !string.IsNullOrWhiteSpace(ApiHash);

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(AppPaths.Settings))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(AppPaths.Settings)) ?? new();
        }
        catch (Exception ex) { AppLog.Error(ex, "Settings load"); }
        return new AppSettings();
    }

    public void Save()
    {
        CardSeconds = Math.Clamp(CardSeconds, 3, 120);
        MaxCards = Math.Clamp(MaxCards, 1, 8);
        try { AppPaths.WriteAtomic(AppPaths.Settings, JsonSerializer.Serialize(this, Json)); }
        catch (Exception ex) { AppLog.Error(ex, "Settings save"); }
    }
}

/// <summary>Windows bilan birga ishga tushish (HKCU\...\Run, admin huquqi kerak emas).</summary>
internal static class StartupManager
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "Attention";

    public static void Sync(bool enabled)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true) ?? Registry.CurrentUser.CreateSubKey(RunKey);
            if (enabled && Environment.ProcessPath is { } exe)
                key.SetValue(ValueName, $"\"{exe}\" --minimized");
            else
                key.DeleteValue(ValueName, throwOnMissingValue: false);
        }
        catch (Exception ex) { AppLog.Error(ex, "Startup sync"); }
    }
}

public enum AttentionKind { Mention, Reply }

/// <summary>Foydalanuvchi e'tiborini talab qiladigan bitta xabar.</summary>
public sealed class AttentionEvent
{
    public AttentionKind Kind { get; init; }
    public long ChatId { get; init; }
    public int MessageId { get; init; }
    public string ChatTitle { get; init; } = "";
    public string Sender { get; init; } = "";
    public string Text { get; init; } = "";
    public bool IsPrivate { get; init; }
    public DateTime Date { get; init; } = DateTime.Now;
    public string? Link { get; init; }

    public string KindLabel => Kind == AttentionKind.Mention ? "@ Mention" : "↩ Reply";
}

/// <summary>Oxirgi bildirishnomalar tarixi (300 tagacha).</summary>
internal sealed class HistoryStore
{
    private const int Max = 300;
    private readonly List<AttentionEvent> _items;

    public event Action? Changed;
    public IReadOnlyList<AttentionEvent> Items => _items;

    private HistoryStore(List<AttentionEvent> items) => _items = items;

    public static HistoryStore Load()
    {
        try
        {
            if (File.Exists(AppPaths.History))
                return new(JsonSerializer.Deserialize<List<AttentionEvent>>(File.ReadAllText(AppPaths.History)) ?? []);
        }
        catch (Exception ex) { AppLog.Error(ex, "History load"); }
        return new([]);
    }

    public void Add(AttentionEvent ev)
    {
        _items.Insert(0, ev);
        if (_items.Count > Max) _items.RemoveRange(Max, _items.Count - Max);
        Save();
    }

    public void Clear() { _items.Clear(); Save(); }

    public int CountToday(AttentionKind kind) => _items.Count(i => i.Kind == kind && i.Date.Date == DateTime.Today);

    private void Save()
    {
        try { AppPaths.WriteAtomic(AppPaths.History, JsonSerializer.Serialize(_items)); }
        catch (Exception ex) { AppLog.Error(ex, "History save"); }
        Changed?.Invoke();
    }
}
