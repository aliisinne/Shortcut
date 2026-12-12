using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Shortcut.App.Localization;
using Shortcut.App.Services;
using Shortcut.App.Themes;
using Shortcut.App.ViewModels;
using Shortcut.App.Views;
using Shortcut.Core.Abstractions;
using Shortcut.Core.Plugins;
using Shortcut.Core.Search;
using Shortcut.Infrastructure.Data;
using Shortcut.Infrastructure.Discovery;
using Shortcut.Infrastructure.Providers;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.App;

public partial class App : System.Windows.Application
{
    private ServiceProvider? _serviceProvider;
    private SingleInstanceService? _singleInstance;
    private TrayIconService? _trayIcon;
    private LauncherWindow? _launcherWindow;
    private SettingsWindow? _settingsWindow;
    private ClipboardWindow? _clipboardWindow;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        DispatcherUnhandledException += (_, args) =>
        {
            LogCrash(args.Exception);
            args.Handled = true;
        };

        bool isSmokeTest = e.Args.Any(a => a.Equals("--smoke-test", StringComparison.OrdinalIgnoreCase));
        bool startMinimized = e.Args.Any(a => a.Equals("--minimized", StringComparison.OrdinalIgnoreCase));

        if (!isSmokeTest)
        {
            _singleInstance = new SingleInstanceService();
            if (!_singleInstance.TryAcquirePrimaryInstance())
            {
                SingleInstanceService.SignalExistingInstance();
                Shutdown(0);
                return;
            }
        }

        string dataDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Shortcut");
        Directory.CreateDirectory(dataDir);

        var services = new ServiceCollection();
        ConfigureServices(services, dataDir);
        _serviceProvider = services.BuildServiceProvider();

        // 1. Initialize database and load settings
        var db = _serviceProvider.GetRequiredService<SqliteDatabase>();
        await db.InitializeAsync();

        var settingsService = _serviceProvider.GetRequiredService<ISettingsService>();
        await settingsService.LoadAsync();

        // 2. Apply Language & Windows 11 Light/Dark/System theme immediately
        var locManager = _serviceProvider.GetRequiredService<LocalizationManager>();
        locManager.ApplyLanguage(settingsService.Current.Language);

        var themeManager = _serviceProvider.GetRequiredService<ThemeManager>();
        themeManager.ApplyTheme(settingsService.Current.ThemeMode);

        // 3. Wire clipboard write helper through UI dispatcher + monitor suppression
        var monitor = _serviceProvider.GetRequiredService<ClipboardMonitorService>();
        var sysLauncher = _serviceProvider.GetRequiredService<WindowsSystemLauncher>();
        sysLauncher.ClipboardWriteDelegate = async text =>
        {
            await Dispatcher.InvokeAsync(() => monitor.SetClipboardTextSafe(text));
        };

        // 4. Register search providers and plugins
        var searchEngine = _serviceProvider.GetRequiredService<SearchEngine>();
        searchEngine.RegisterProvider(_serviceProvider.GetRequiredService<FavoritesSearchProvider>());
        searchEngine.RegisterProvider(_serviceProvider.GetRequiredService<ApplicationSearchProvider>());
        searchEngine.RegisterProvider(_serviceProvider.GetRequiredService<QuickCommandsProvider>());
        searchEngine.RegisterProvider(_serviceProvider.GetRequiredService<FileSearchProvider>());
        searchEngine.RegisterProvider(_serviceProvider.GetRequiredService<ClipboardSearchProvider>());

        var pluginManager = _serviceProvider.GetRequiredService<PluginManager>();
        pluginManager.RegisterBuiltInPlugin(new CalculatorPlugin());
        pluginManager.RegisterBuiltInPlugin(new DirectPathPlugin());
        await pluginManager.InitializeAllAsync(new PluginContext
        {
            SettingsService = settingsService,
            SystemLauncher = sysLauncher,
            DataDirectory = dataDir
        });

        // 5. Create core views
        _launcherWindow = _serviceProvider.GetRequiredService<LauncherWindow>();
        var launcherVm = _serviceProvider.GetRequiredService<LauncherViewModel>();
        launcherVm.RequestOpenSettings += (_, _) => OpenSettings();
        launcherVm.RequestOpenClipboard += (_, _) => OpenClipboard();

        // 6. Start Global Hotkey & Clipboard Monitor
        var hotkeyService = _serviceProvider.GetRequiredService<GlobalHotkeyService>();
        hotkeyService.HotkeyPressed += (_, _) => Dispatcher.Invoke(() => _launcherWindow.ToggleLauncher());
        var hotkeyResult = hotkeyService.RegisterWithFallback(settingsService.Current.LauncherHotkey);

        monitor.Start();
        var clipRepo = _serviceProvider.GetRequiredService<IClipboardRepository>();
        _ = clipRepo.PruneOlderThanAsync(settingsService.Current.Clipboard.RetentionDays);

        // 7. System Tray
        _trayIcon = _serviceProvider.GetRequiredService<TrayIconService>();
        _trayIcon.Initialize(settingsService.Current.Clipboard.IsPaused);
        if (hotkeyResult.ActiveGesture is not null)
        {
            _trayIcon.UpdateTooltip(hotkeyResult.ActiveGesture.FormatDisplay());
        }
        _trayIcon.OpenLauncherRequested += (_, _) => Dispatcher.Invoke(() => _launcherWindow.ShowAndFocus());
        _trayIcon.OpenClipboardRequested += (_, _) => Dispatcher.Invoke(OpenClipboard);
        _trayIcon.OpenSettingsRequested += (_, _) => Dispatcher.Invoke(() => OpenSettings());
        _trayIcon.RebuildIndexRequested += (_, _) => _ = RefreshIndexesAsync();
        _trayIcon.TogglePauseClipboardRequested += async (_, _) =>
        {
            var s = settingsService.Current;
            s.Clipboard.IsPaused = !s.Clipboard.IsPaused;
            await settingsService.SaveAsync(s);
            _trayIcon.UpdateClipboardPausedState(s.Clipboard.IsPaused);
        };
        _trayIcon.ExitRequested += (_, _) => Dispatcher.Invoke(ExitApplicationAsync);

        settingsService.SettingsChanged += (_, updated) =>
        {
            Dispatcher.Invoke(() =>
            {
                _trayIcon.UpdateClipboardPausedState(updated.Clipboard.IsPaused);
                _trayIcon.UpdateTooltip(updated.LauncherHotkey.FormatDisplay());
            });
        };

        if (_singleInstance is not null)
        {
            _singleInstance.SecondInstanceLaunched += (_, _) => Dispatcher.Invoke(() => _launcherWindow.ShowAndFocus());
        }

        // 8. Kick off non-blocking background app discovery + file indexing
        _ = RefreshIndexesAsync();

        if (isSmokeTest)
        {
            _launcherWindow.ShowAndFocus();
            await Task.Delay(1200);
            ExitApplicationAsync();
            return;
        }

        if (!startMinimized)
        {
            _launcherWindow.ShowAndFocus();
            if (!string.IsNullOrWhiteSpace(hotkeyResult.ErrorMessage))
            {
                launcherVm.ShowTransientNotice(hotkeyResult.ErrorMessage, isError: !hotkeyResult.Success);
            }
        }
    }

    private async Task RefreshIndexesAsync()
    {
        if (_serviceProvider is null) return;
        var appDiscovery = _serviceProvider.GetRequiredService<WindowsAppDiscoveryService>();
        var fileIndex = _serviceProvider.GetRequiredService<FileIndexService>();
        var settingsVm = _serviceProvider.GetService<SettingsViewModel>();

        try
        {
            await Task.WhenAll(appDiscovery.RefreshAsync(), fileIndex.RebuildIndexAsync());
            if (settingsVm is not null)
            {
                Dispatcher.Invoke(settingsVm.UpdateIndexStats);
            }
        }
        catch { }
    }

    private void OpenSettings(int sectionIndex = 0)
    {
        if (_serviceProvider is null) return;
        _settingsWindow ??= _serviceProvider.GetRequiredService<SettingsWindow>();
        _settingsWindow.ShowAndLoad(sectionIndex);
    }

    private void OpenClipboard()
    {
        if (_serviceProvider is null) return;
        _clipboardWindow ??= _serviceProvider.GetRequiredService<ClipboardWindow>();
        _clipboardWindow.ShowAndLoad();
    }

    private async void ExitApplicationAsync()
    {
        try
        {
            if (_serviceProvider is not null)
            {
                var settings = _serviceProvider.GetRequiredService<ISettingsService>().Current;
                if (settings.Clipboard.ClearOnExit)
                {
                    var clipRepo = _serviceProvider.GetRequiredService<IClipboardRepository>();
                    await clipRepo.ClearAsync(keepPinned: true);
                }
            }
        }
        catch { }

        _trayIcon?.Dispose();
        _singleInstance?.Dispose();
        _serviceProvider?.Dispose();
        Shutdown(0);
    }

    private static void ConfigureServices(IServiceCollection services, string dataDir)
    {
        string dbPath = Path.Combine(dataDir, "shortcut.db");
        string settingsPath = Path.Combine(dataDir, "settings.json");
        string pluginsDir = Path.Combine(dataDir, "Plugins");

        services.AddSingleton(new SqliteDatabase(dbPath));
        services.AddSingleton<ISettingsService>(new SettingsService(settingsPath));
        services.AddSingleton<IUsageRepository, UsageRepository>();
        services.AddSingleton<IFavoritesRepository, FavoritesRepository>();
        services.AddSingleton<IClipboardRepository, ClipboardRepository>();

        services.AddSingleton<WindowsSystemLauncher>();
        services.AddSingleton<ISystemLauncher>(sp => sp.GetRequiredService<WindowsSystemLauncher>());
        services.AddSingleton<ShellIconExtractor>();
        services.AddSingleton<GlobalHotkeyService>();
        services.AddSingleton<ClipboardMonitorService>();
        services.AddSingleton<StartupRegistryService>();
        services.AddSingleton<LocalizationManager>();
        services.AddSingleton<ThemeManager>();
        services.AddSingleton<TrayIconService>();

        services.AddSingleton<WindowsAppDiscoveryService>();
        services.AddSingleton<FileIndexService>();

        services.AddSingleton<QuickCommandsProvider>();
        services.AddSingleton<ApplicationSearchProvider>();
        services.AddSingleton<FileSearchProvider>();
        services.AddSingleton<ClipboardSearchProvider>();
        services.AddSingleton<FavoritesSearchProvider>();

        services.AddSingleton<SearchEngine>();
        services.AddSingleton(sp => new PluginManager(
            sp.GetRequiredService<SearchEngine>(),
            sp.GetRequiredService<ISettingsService>(),
            pluginsDir));

        services.AddSingleton<LauncherViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<ClipboardViewModel>();

        services.AddSingleton<LauncherWindow>();
        services.AddSingleton<SettingsWindow>();
        services.AddSingleton<ClipboardWindow>();
    }

    private static void LogCrash(Exception ex)
    {
        try
        {
            string logDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Shortcut", "logs");
            Directory.CreateDirectory(logDir);
            string logPath = Path.Combine(logDir, "error.log");
            File.AppendAllText(logPath, $"[{DateTimeOffset.Now:O}] {ex}\r\n\r\n");
        }
        catch { }
    }
}
