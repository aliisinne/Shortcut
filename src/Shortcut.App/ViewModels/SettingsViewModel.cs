using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Reflection;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shortcut.App.Localization;
using Shortcut.App.Themes;
using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;
using Shortcut.Core.Plugins;
using Shortcut.Infrastructure.Discovery;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.App.ViewModels;

public sealed partial class PluginItemViewModel : ObservableObject
{
    public PluginInfo Info { get; }

    [ObservableProperty]
    private bool _isEnabled;

    public string Id => Info.Id;
    public string Name => Info.Name;
    public string Version => $"v{Info.Version}";
    public string Description => Info.Description;
    public string Author => Info.Author;
    public string KindLabel => Info.IsBuiltIn ? "Built-in" : "External";
    public string PrefixBadge => string.IsNullOrWhiteSpace(Info.TriggerPrefix) ? "Automatic" : $"Prefix: {Info.TriggerPrefix}";

    public PluginItemViewModel(PluginInfo info)
    {
        Info = info;
        _isEnabled = info.IsEnabled;
    }
}

public sealed partial class SettingsViewModel : ObservableObject
{
    private readonly ISettingsService _settingsService;
    private readonly ThemeManager _themeManager;
    private readonly LocalizationManager _localizationManager;
    private readonly GlobalHotkeyService _hotkeyService;
    private readonly StartupRegistryService _startupService;
    private readonly WindowsAppDiscoveryService _appDiscovery;
    private readonly FileIndexService _fileIndexService;
    private readonly IFavoritesRepository _favoritesRepository;
    private readonly IUsageRepository _usageRepository;
    private readonly IClipboardRepository _clipboardRepository;
    private readonly ISystemLauncher _systemLauncher;
    private readonly PluginManager _pluginManager;
    private bool _isLoading;

    public ObservableCollection<string> IndexedFolders { get; } = new();
    public ObservableCollection<string> ExcludedApps { get; } = new();
    public ObservableCollection<FavoriteEntry> Favorites { get; } = new();
    public ObservableCollection<PluginItemViewModel> Plugins { get; } = new();

    public IReadOnlyList<AppThemeMode> ThemeModes { get; } = new[] { AppThemeMode.System, AppThemeMode.Light, AppThemeMode.Dark };
    public IReadOnlyList<LanguageOption> Languages => LocalizationManager.SupportedLanguages;

    [ObservableProperty] private int _selectedSectionIndex;
    [ObservableProperty] private LanguageOption _selectedLanguage = LocalizationManager.SupportedLanguages[0];
    [ObservableProperty] private AppThemeMode _themeMode;
    [ObservableProperty] private HotkeyGesture _launcherHotkey = HotkeyGesture.Default;
    [ObservableProperty] private string? _hotkeyStatusMessage;
    [ObservableProperty] private bool _isHotkeyStatusError;
    [ObservableProperty] private bool _launchAtStartup;
    [ObservableProperty] private bool _hideOnDeactivate;
    [ObservableProperty] private bool _openOnActiveMonitor;

    // Search settings
    [ObservableProperty] private int _maxResults = 12;
    [ObservableProperty] private bool _searchApplications = true;
    [ObservableProperty] private bool _searchFilesAndFolders = true;
    [ObservableProperty] private bool _searchCommands = true;
    [ObservableProperty] private bool _searchClipboardInUniversal = true;
    [ObservableProperty] private bool _showFavoritesOnEmptyQuery = true;
    [ObservableProperty] private bool _showRecentOnEmptyQuery = true;
    [ObservableProperty] private bool _enableFuzzyTypoTolerance = true;
    [ObservableProperty] private string _indexStatsText = "Indexing...";
    [ObservableProperty] private bool _isRebuildingIndex;

    // Clipboard settings
    [ObservableProperty] private bool _clipboardEnabled = true;
    [ObservableProperty] private bool _clipboardPaused;
    [ObservableProperty] private int _clipboardMaxItems = 150;
    [ObservableProperty] private int _clipboardRetentionDays = 30;
    [ObservableProperty] private bool _respectWindowsPrivacyFormats = true;
    [ObservableProperty] private bool _filterSensitivePatterns = true;
    [ObservableProperty] private bool _clearClipboardOnExit;
    [ObservableProperty] private string _newExcludedAppName = string.Empty;

    // Privacy settings
    [ObservableProperty] private bool _trackRecentUsage = true;
    [ObservableProperty] private bool _confirmRiskyCommands = true;

    // Status feedback
    [ObservableProperty] private string? _toastMessage;

    public string AppVersion => Assembly.GetEntryAssembly()?.GetName().Version?.ToString(3) ?? "1.0.0";
    public string VersionFormatted => _localizationManager.Format("Loc_VersionFormat", AppVersion);
    public string AboutMetaFormatted => _localizationManager.Format("Loc_Settings_About_Meta", AppVersion);
    public string SettingsPath => _settingsService.SettingsFilePath;
    public string PluginsPath => _pluginManager.PluginsDirectory;

    public SettingsViewModel(
        ISettingsService settingsService,
        ThemeManager themeManager,
        LocalizationManager localizationManager,
        GlobalHotkeyService hotkeyService,
        StartupRegistryService startupService,
        WindowsAppDiscoveryService appDiscovery,
        FileIndexService fileIndexService,
        IFavoritesRepository favoritesRepository,
        IUsageRepository usageRepository,
        IClipboardRepository clipboardRepository,
        ISystemLauncher systemLauncher,
        PluginManager pluginManager)
    {
        _settingsService = settingsService;
        _themeManager = themeManager;
        _localizationManager = localizationManager;
        _hotkeyService = hotkeyService;
        _startupService = startupService;
        _appDiscovery = appDiscovery;
        _fileIndexService = fileIndexService;
        _favoritesRepository = favoritesRepository;
        _usageRepository = usageRepository;
        _clipboardRepository = clipboardRepository;
        _systemLauncher = systemLauncher;
        _pluginManager = pluginManager;

        _localizationManager.LanguageChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(VersionFormatted));
            OnPropertyChanged(nameof(AboutMetaFormatted));
            UpdateIndexStats();
        };
    }

    public async Task LoadAsync()
    {
        _isLoading = true;
        try
        {
            var s = _settingsService.Current;
            SelectedLanguage = Languages.FirstOrDefault(l => l.Code.Equals(s.Language, StringComparison.OrdinalIgnoreCase)) ?? Languages[0];
            ThemeMode = s.ThemeMode;
            LauncherHotkey = new HotkeyGesture
            {
                Modifiers = s.LauncherHotkey.Modifiers,
                VirtualKey = s.LauncherHotkey.VirtualKey,
                KeyDisplay = s.LauncherHotkey.KeyDisplay
            };
            LaunchAtStartup = _startupService.IsEnabled() || s.LaunchAtStartup;
            HideOnDeactivate = s.HideOnDeactivate;
            OpenOnActiveMonitor = s.OpenOnActiveMonitor;

            MaxResults = s.Search.MaxResults;
            SearchApplications = s.Search.SearchApplications;
            SearchFilesAndFolders = s.Search.SearchFilesAndFolders;
            SearchCommands = s.Search.SearchCommands;
            SearchClipboardInUniversal = s.Search.SearchClipboardInUniversal;
            ShowFavoritesOnEmptyQuery = s.Search.ShowFavoritesOnEmptyQuery;
            ShowRecentOnEmptyQuery = s.Search.ShowRecentOnEmptyQuery;
            EnableFuzzyTypoTolerance = s.Search.EnableFuzzyTypoTolerance;

            IndexedFolders.Clear();
            foreach (string f in s.Search.IndexedFolders) IndexedFolders.Add(f);

            ClipboardEnabled = s.Clipboard.Enabled;
            ClipboardPaused = s.Clipboard.IsPaused;
            ClipboardMaxItems = s.Clipboard.MaxHistoryItems;
            ClipboardRetentionDays = s.Clipboard.RetentionDays;
            RespectWindowsPrivacyFormats = s.Clipboard.RespectWindowsPrivacyFormats;
            FilterSensitivePatterns = s.Clipboard.FilterSensitivePatterns;
            ClearClipboardOnExit = s.Clipboard.ClearOnExit;

            ExcludedApps.Clear();
            foreach (string app in s.Clipboard.ExcludedApps) ExcludedApps.Add(app);

            TrackRecentUsage = s.Privacy.TrackRecentUsage;
            ConfirmRiskyCommands = s.Privacy.ConfirmRiskyCommands;

            await RefreshFavoritesAsync();
            RefreshPlugins();
            UpdateIndexStats();
        }
        finally
        {
            _isLoading = false;
        }
    }

    public async Task ApplyHotkeyAsync(HotkeyGesture newGesture)
    {
        var previous = _settingsService.Current.LauncherHotkey;
        var res = _hotkeyService.Register(newGesture);

        if (!res.Success)
        {
            IsHotkeyStatusError = true;
            HotkeyStatusMessage = res.ErrorMessage ?? "Hotkey registration failed.";
            // Restore previous working hotkey
            _hotkeyService.Register(previous);
            LauncherHotkey = previous;
            return;
        }

        IsHotkeyStatusError = false;
        HotkeyStatusMessage = _localizationManager.Format("Loc_Hotkey_Updated", newGesture.FormatDisplay());
        LauncherHotkey = newGesture;
        await SaveCurrentSettingsAsync();
    }

    partial void OnSelectedLanguageChanged(LanguageOption value)
    {
        if (_isLoading || value is null) return;
        _localizationManager.ApplyLanguage(value.Code);
        _ = SaveCurrentSettingsAsync();
    }

    partial void OnThemeModeChanged(AppThemeMode value)
    {
        if (_isLoading) return;
        _themeManager.ApplyTheme(value);
        _ = SaveCurrentSettingsAsync();
    }

    partial void OnLaunchAtStartupChanged(bool value)
    {
        if (_isLoading) return;
        bool ok = _startupService.SetEnabled(value);
        ToastMessage = ok
            ? (value ? "Shortcut will start with Windows." : "Removed Shortcut from Windows startup.")
            : "Could not update Windows startup registry entry.";
        _ = SaveCurrentSettingsAsync();
    }

    partial void OnHideOnDeactivateChanged(bool value) => SaveIfReady();
    partial void OnOpenOnActiveMonitorChanged(bool value) => SaveIfReady();
    partial void OnMaxResultsChanged(int value) => SaveIfReady();
    partial void OnSearchApplicationsChanged(bool value) => SaveIfReady();
    partial void OnSearchFilesAndFoldersChanged(bool value) => SaveIfReady();
    partial void OnSearchCommandsChanged(bool value) => SaveIfReady();
    partial void OnSearchClipboardInUniversalChanged(bool value) => SaveIfReady();
    partial void OnShowFavoritesOnEmptyQueryChanged(bool value) => SaveIfReady();
    partial void OnShowRecentOnEmptyQueryChanged(bool value) => SaveIfReady();
    partial void OnEnableFuzzyTypoToleranceChanged(bool value) => SaveIfReady();
    partial void OnClipboardEnabledChanged(bool value) => SaveIfReady();
    partial void OnClipboardPausedChanged(bool value) => SaveIfReady();
    partial void OnClipboardMaxItemsChanged(int value) => SaveIfReady();
    partial void OnClipboardRetentionDaysChanged(int value) => SaveIfReady();
    partial void OnRespectWindowsPrivacyFormatsChanged(bool value) => SaveIfReady();
    partial void OnFilterSensitivePatternsChanged(bool value) => SaveIfReady();
    partial void OnClearClipboardOnExitChanged(bool value) => SaveIfReady();
    partial void OnTrackRecentUsageChanged(bool value) => SaveIfReady();
    partial void OnConfirmRiskyCommandsChanged(bool value) => SaveIfReady();

    private void SaveIfReady()
    {
        if (!_isLoading) _ = SaveCurrentSettingsAsync();
    }

    public async Task SaveCurrentSettingsAsync()
    {
        var s = _settingsService.Current;
        s.Language = SelectedLanguage?.Code ?? "en";
        s.ThemeMode = ThemeMode;
        s.LauncherHotkey = LauncherHotkey;
        s.LaunchAtStartup = LaunchAtStartup;
        s.HideOnDeactivate = HideOnDeactivate;
        s.OpenOnActiveMonitor = OpenOnActiveMonitor;

        s.Search.MaxResults = Math.Clamp(MaxResults, 5, 50);
        s.Search.SearchApplications = SearchApplications;
        s.Search.SearchFilesAndFolders = SearchFilesAndFolders;
        s.Search.SearchCommands = SearchCommands;
        s.Search.SearchClipboardInUniversal = SearchClipboardInUniversal;
        s.Search.ShowFavoritesOnEmptyQuery = ShowFavoritesOnEmptyQuery;
        s.Search.ShowRecentOnEmptyQuery = ShowRecentOnEmptyQuery;
        s.Search.EnableFuzzyTypoTolerance = EnableFuzzyTypoTolerance;
        s.Search.IndexedFolders = IndexedFolders.ToList();

        s.Clipboard.Enabled = ClipboardEnabled;
        s.Clipboard.IsPaused = ClipboardPaused;
        s.Clipboard.MaxHistoryItems = Math.Clamp(ClipboardMaxItems, 10, 1000);
        s.Clipboard.RetentionDays = Math.Clamp(ClipboardRetentionDays, 1, 365);
        s.Clipboard.RespectWindowsPrivacyFormats = RespectWindowsPrivacyFormats;
        s.Clipboard.FilterSensitivePatterns = FilterSensitivePatterns;
        s.Clipboard.ClearOnExit = ClearClipboardOnExit;
        s.Clipboard.ExcludedApps = ExcludedApps.ToList();

        s.Privacy.TrackRecentUsage = TrackRecentUsage;
        s.Privacy.ConfirmRiskyCommands = ConfirmRiskyCommands;

        await _settingsService.SaveAsync(s);
    }

    [RelayCommand]
    private async Task AddIndexedFolderAsync()
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Select a folder for Shortcut to index",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK &&
            !string.IsNullOrWhiteSpace(dialog.SelectedPath))
        {
            if (!IndexedFolders.Contains(dialog.SelectedPath, StringComparer.OrdinalIgnoreCase))
            {
                IndexedFolders.Add(dialog.SelectedPath);
                await SaveCurrentSettingsAsync();
                await RebuildIndexAsync();
            }
        }
    }

    [RelayCommand]
    private async Task RemoveIndexedFolderAsync(string? folder)
    {
        if (string.IsNullOrWhiteSpace(folder)) return;
        if (IndexedFolders.Remove(folder))
        {
            await SaveCurrentSettingsAsync();
            await RebuildIndexAsync();
        }
    }

    [RelayCommand]
    public async Task RebuildIndexAsync()
    {
        if (IsRebuildingIndex) return;
        IsRebuildingIndex = true;
        IndexStatsText = _localizationManager.Get("Loc_Settings_Search_Scanning", "Scanning...");
        try
        {
            await Task.WhenAll(_appDiscovery.RefreshAsync(), _fileIndexService.RebuildIndexAsync());
            UpdateIndexStats();
            ToastMessage = _localizationManager.Get("Loc_Settings_AutoSaved");
        }
        finally
        {
            IsRebuildingIndex = false;
        }
    }

    [RelayCommand]
    private async Task AddExcludedAppAsync()
    {
        string name = NewExcludedAppName.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;

        if (!ExcludedApps.Contains(name, StringComparer.OrdinalIgnoreCase))
        {
            ExcludedApps.Add(name);
            NewExcludedAppName = string.Empty;
            await SaveCurrentSettingsAsync();
        }
    }

    [RelayCommand]
    private async Task RemoveExcludedAppAsync(string? appName)
    {
        if (string.IsNullOrWhiteSpace(appName)) return;
        if (ExcludedApps.Remove(appName))
        {
            await SaveCurrentSettingsAsync();
        }
    }

    [RelayCommand]
    private async Task RemoveFavoriteAsync(FavoriteEntry? fav)
    {
        if (fav is null) return;
        await _favoritesRepository.RemoveAsync(fav.ItemId);
        await RefreshFavoritesAsync();
        ToastMessage = $"Removed '{fav.Title}' from favorites.";
    }

    [RelayCommand]
    private async Task MoveFavoriteUpAsync(FavoriteEntry? fav)
    {
        if (fav is null) return;
        int idx = Favorites.IndexOf(fav);
        if (idx <= 0) return;

        Favorites.Move(idx, idx - 1);
        await _favoritesRepository.ReorderAsync(Favorites.Select(f => f.ItemId).ToList());
    }

    [RelayCommand]
    private async Task MoveFavoriteDownAsync(FavoriteEntry? fav)
    {
        if (fav is null) return;
        int idx = Favorites.IndexOf(fav);
        if (idx < 0 || idx >= Favorites.Count - 1) return;

        Favorites.Move(idx, idx + 1);
        await _favoritesRepository.ReorderAsync(Favorites.Select(f => f.ItemId).ToList());
    }

    [RelayCommand]
    private async Task LaunchFavoriteAsync(FavoriteEntry? fav)
    {
        if (fav is null) return;
        await _systemLauncher.OpenTargetAsync(fav.Target, fav.Arguments, false);
    }

    [RelayCommand]
    private async Task TogglePluginAsync(PluginItemViewModel? vm)
    {
        if (vm is null) return;
        await _pluginManager.SetPluginEnabledAsync(vm.Id, vm.IsEnabled);
        ToastMessage = $"{vm.Name} {(vm.IsEnabled ? "enabled" : "disabled")}.";
    }

    [RelayCommand]
    private void OpenPluginsFolder()
    {
        Directory.CreateDirectory(_pluginManager.PluginsDirectory);
        Process.Start(new ProcessStartInfo(_pluginManager.PluginsDirectory) { UseShellExecute = true });
    }

    [RelayCommand]
    private void OpenDataFolder()
    {
        string? dir = Path.GetDirectoryName(_settingsService.SettingsFilePath);
        if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
        {
            Process.Start(new ProcessStartInfo(dir) { UseShellExecute = true });
        }
    }

    [RelayCommand]
    private async Task ClearRecentHistoryAsync()
    {
        await _usageRepository.ClearAllAsync();
        ToastMessage = "Recent usage history cleared.";
    }

    [RelayCommand]
    private async Task ClearClipboardHistoryAsync()
    {
        await _clipboardRepository.ClearAsync(keepPinned: false);
        ToastMessage = "All clipboard history cleared.";
    }

    [RelayCommand]
    private async Task ResetDefaultsAsync()
    {
        await _settingsService.ResetToDefaultsAsync();
        _localizationManager.ApplyLanguage(_settingsService.Current.Language);
        _themeManager.ApplyTheme(_settingsService.Current.ThemeMode);
        _hotkeyService.RegisterWithFallback(_settingsService.Current.LauncherHotkey);
        await LoadAsync();
        ToastMessage = _localizationManager.Get("Loc_Settings_AutoSaved");
    }

    public async Task RefreshFavoritesAsync()
    {
        var items = await _favoritesRepository.GetAllAsync();
        Favorites.Clear();
        foreach (var item in items) Favorites.Add(item);
    }

    private void RefreshPlugins()
    {
        Plugins.Clear();
        foreach (var info in _pluginManager.LoadedPlugins)
        {
            Plugins.Add(new PluginItemViewModel(info));
        }
    }

    public void UpdateIndexStats()
    {
        IndexStatsText = _localizationManager.Format("Loc_Settings_Search_IndexStatsFormat", _appDiscovery.Count, _fileIndexService.IndexedCount);
    }
}
