using System.Text.Json;
using System.Text.Json.Serialization;
using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;

namespace Shortcut.Infrastructure.Data;

public sealed class SettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly SemaphoreSlim _gate = new(1, 1);

    public AppSettings Current { get; private set; } = AppSettings.CreateDefault();
    public string SettingsFilePath { get; }
    public event EventHandler<AppSettings>? SettingsChanged;

    public SettingsService(string settingsFilePath)
    {
        SettingsFilePath = settingsFilePath;
    }

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!File.Exists(SettingsFilePath))
            {
                Current = AppSettings.CreateDefault();
                await SaveLockedAsync(Current, cancellationToken).ConfigureAwait(false);
                return;
            }

            try
            {
                string json = await File.ReadAllTextAsync(SettingsFilePath, cancellationToken).ConfigureAwait(false);
                var parsed = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions);
                Current = Sanitize(parsed ?? AppSettings.CreateDefault());
            }
            catch
            {
                // Recover gracefully from corrupted settings file
                Current = AppSettings.CreateDefault();
                await SaveLockedAsync(Current, cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        var sanitized = Sanitize(settings);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            Current = sanitized;
            await SaveLockedAsync(sanitized, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }

        SettingsChanged?.Invoke(this, Current);
    }

    public async Task ResetToDefaultsAsync(CancellationToken cancellationToken = default)
    {
        var defaults = AppSettings.CreateDefault();
        await SaveAsync(defaults, cancellationToken).ConfigureAwait(false);
    }

    private async Task SaveLockedAsync(AppSettings settings, CancellationToken cancellationToken)
    {
        string? dir = Path.GetDirectoryName(SettingsFilePath);
        if (!string.IsNullOrWhiteSpace(dir))
        {
            Directory.CreateDirectory(dir);
        }

        string tempPath = SettingsFilePath + ".tmp";
        string json = JsonSerializer.Serialize(settings, JsonOptions);
        await File.WriteAllTextAsync(tempPath, json, cancellationToken).ConfigureAwait(false);
        File.Move(tempPath, SettingsFilePath, overwrite: true);
    }

    private static AppSettings Sanitize(AppSettings settings)
    {
        if (string.IsNullOrWhiteSpace(settings.Language) ||
            !AppSettings.SupportedLanguages.Contains(settings.Language, StringComparer.OrdinalIgnoreCase))
        {
            settings.Language = "en";
        }
        else
        {
            settings.Language = AppSettings.SupportedLanguages.First(
                l => l.Equals(settings.Language, StringComparison.OrdinalIgnoreCase));
        }

        settings.LauncherHotkey ??= HotkeyGesture.Default;
        if (!settings.LauncherHotkey.IsValid)
        {
            settings.LauncherHotkey = HotkeyGesture.Default;
        }

        settings.Search ??= new SearchSettings();
        settings.Search.MaxResults = Math.Clamp(settings.Search.MaxResults, 5, 50);
        settings.Search.MaxIndexedDepth = Math.Clamp(settings.Search.MaxIndexedDepth, 1, 10);
        settings.Search.MaxIndexedFiles = Math.Clamp(settings.Search.MaxIndexedFiles, 1000, 100000);
        settings.Search.IndexedFolders ??= AppSettings.GetDefaultIndexedFolders();
        settings.Search.ExcludedFolderNames ??= new SearchSettings().ExcludedFolderNames;

        settings.Clipboard ??= new ClipboardSettings();
        settings.Clipboard.MaxHistoryItems = Math.Clamp(settings.Clipboard.MaxHistoryItems, 10, 1000);
        settings.Clipboard.RetentionDays = Math.Clamp(settings.Clipboard.RetentionDays, 1, 365);
        settings.Clipboard.MaxItemCharacterLength = Math.Clamp(settings.Clipboard.MaxItemCharacterLength, 256, 200000);
        settings.Clipboard.ExcludedApps ??= new ClipboardSettings().ExcludedApps;

        settings.Privacy ??= new PrivacySettings();
        settings.PluginStates ??= new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        return settings;
    }
}
