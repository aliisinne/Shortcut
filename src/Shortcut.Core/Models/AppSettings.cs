namespace Shortcut.Core.Models;

[Flags]
public enum HotkeyModifiers
{
    None = 0,
    Alt = 1,
    Control = 2,
    Shift = 4,
    Windows = 8
}

public sealed class HotkeyGesture : IEquatable<HotkeyGesture>
{
    public HotkeyModifiers Modifiers { get; set; } = HotkeyModifiers.Alt;
    public int VirtualKey { get; set; } = 0x20; // VK_SPACE
    public string KeyDisplay { get; set; } = "Space";

    public static HotkeyGesture Default => new()
    {
        Modifiers = HotkeyModifiers.Alt,
        VirtualKey = 0x20,
        KeyDisplay = "Space"
    };

    public bool IsValid => Modifiers != HotkeyModifiers.None && VirtualKey > 0;

    public string FormatDisplay()
    {
        var parts = new List<string>(4);
        if (Modifiers.HasFlag(HotkeyModifiers.Control)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Windows)) parts.Add("Win");
        parts.Add(string.IsNullOrWhiteSpace(KeyDisplay) ? $"0x{VirtualKey:X2}" : KeyDisplay);
        return string.Join(" + ", parts);
    }

    public bool Equals(HotkeyGesture? other)
    {
        if (other is null) return false;
        return Modifiers == other.Modifiers && VirtualKey == other.VirtualKey;
    }

    public override bool Equals(object? obj) => Equals(obj as HotkeyGesture);
    public override int GetHashCode() => HashCode.Combine(Modifiers, VirtualKey);
    public override string ToString() => FormatDisplay();
}

public sealed class SearchSettings
{
    public int MaxResults { get; set; } = 12;
    public bool SearchApplications { get; set; } = true;
    public bool SearchFilesAndFolders { get; set; } = true;
    public bool SearchCommands { get; set; } = true;
    public bool SearchClipboardInUniversal { get; set; } = true;
    public bool ShowFavoritesOnEmptyQuery { get; set; } = true;
    public bool ShowRecentOnEmptyQuery { get; set; } = true;
    public bool EnableFuzzyTypoTolerance { get; set; } = true;
    public int MaxIndexedDepth { get; set; } = 5;
    public int MaxIndexedFiles { get; set; } = 25000;
    public List<string> IndexedFolders { get; set; } = new();
    public List<string> ExcludedFolderNames { get; set; } = new()
    {
        ".git", ".vs", ".vscode", ".idea", ".next", ".nuxt", ".cache", ".gradle",
        "node_modules", "bin", "obj", "packages", "dist", "build", "target",
        "$RECYCLE.BIN", "System Volume Information", "__pycache__", ".venv", "venv"
    };
}

public sealed class ClipboardSettings
{
    public bool Enabled { get; set; } = true;
    public bool IsPaused { get; set; } = false;
    public int MaxHistoryItems { get; set; } = 150;
    public int RetentionDays { get; set; } = 30;
    public int MaxItemCharacterLength { get; set; } = 20000;
    public bool RespectWindowsPrivacyFormats { get; set; } = true;
    public bool FilterSensitivePatterns { get; set; } = true;
    public bool ClearOnExit { get; set; } = false;
    public List<string> ExcludedApps { get; set; } = new()
    {
        "KeePass", "KeePassXC", "1Password", "Bitwarden", "Dashlane", "LastPass", "Enpass", "RoboForm"
    };
}

public sealed class PrivacySettings
{
    public bool TrackRecentUsage { get; set; } = true;
    public bool ConfirmRiskyCommands { get; set; } = true;
}

public sealed class AppSettings
{
    public static readonly string[] SupportedLanguages = { "en", "tr", "ru", "zh-CN" };

    public string Language { get; set; } = "en";
    public AppThemeMode ThemeMode { get; set; } = AppThemeMode.System;
    public HotkeyGesture LauncherHotkey { get; set; } = HotkeyGesture.Default;
    public bool LaunchAtStartup { get; set; } = false;
    public bool HideOnDeactivate { get; set; } = true;
    public bool ShowInSystemTray { get; set; } = true;
    public bool OpenOnActiveMonitor { get; set; } = true;
    public SearchSettings Search { get; set; } = new();
    public ClipboardSettings Clipboard { get; set; } = new();
    public PrivacySettings Privacy { get; set; } = new();
    public Dictionary<string, bool> PluginStates { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public static AppSettings CreateDefault()
    {
        var settings = new AppSettings();
        settings.Search.IndexedFolders = GetDefaultIndexedFolders();
        return settings;
    }

    public static List<string> GetDefaultIndexedFolders()
    {
        var folders = new List<string>();
        void TryAdd(string? path)
        {
            if (!string.IsNullOrWhiteSpace(path) && Directory.Exists(path) &&
                !folders.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                folders.Add(path);
            }
        }

        TryAdd(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory));
        TryAdd(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
        TryAdd(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
        TryAdd(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures));
        TryAdd(Environment.GetFolderPath(Environment.SpecialFolder.MyMusic));
        TryAdd(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
        return folders;
    }
}

public sealed class PluginInfo
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Version { get; init; }
    public required string Description { get; init; }
    public string Author { get; init; } = "Shortcut";
    public string? TriggerPrefix { get; init; }
    public bool IsBuiltIn { get; init; }
    public bool IsEnabled { get; set; } = true;
}
