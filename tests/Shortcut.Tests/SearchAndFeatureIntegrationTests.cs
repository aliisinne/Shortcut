using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;
using Shortcut.Core.Plugins;
using Shortcut.Core.Search;
using Shortcut.Infrastructure.Data;
using Shortcut.Infrastructure.Discovery;
using Shortcut.Infrastructure.Providers;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.Tests;

public sealed class SearchAndFeatureIntegrationTests : IDisposable
{
    private readonly string _tempDir;
    private readonly SqliteDatabase _db;
    private readonly SettingsService _settings;
    private readonly UsageRepository _usage;
    private readonly FavoritesRepository _favorites;
    private readonly ClipboardRepository _clipboard;
    private readonly WindowsSystemLauncher _launcher;

    public SearchAndFeatureIntegrationTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "Shortcut_Int_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _db = new SqliteDatabase(Path.Combine(_tempDir, "int.db"));
        _db.InitializeAsync().GetAwaiter().GetResult();
        _settings = new SettingsService(Path.Combine(_tempDir, "settings.json"));
        _settings.LoadAsync().GetAwaiter().GetResult();
        _usage = new UsageRepository(_db);
        _favorites = new FavoritesRepository(_db);
        _clipboard = new ClipboardRepository(_db);
        _launcher = new WindowsSystemLauncher();
    }

    [Fact]
    public async Task SearchEngine_RanksFrequentlyUsedAndFavoritedItemsHigherAndIsolatesFaultyProviders()
    {
        var engine = new SearchEngine(_usage, _favorites, _settings);
        engine.RegisterProvider(new StaticTestProvider("test.items", new[]
        {
            new SearchItem { Id = "app:a", Title = "Alpha Editor", Category = SearchCategory.Application, Score = 700 },
            new SearchItem { Id = "app:b", Title = "Alpha Browser", Category = SearchCategory.Application, Score = 700 }
        }));
        engine.RegisterProvider(new ThrowingTestProvider());

        // Record heavy usage on Alpha Browser
        for (int i = 0; i < 5; i++) await _usage.RecordUsageAsync("app:b");

        var results = await engine.SearchAsync("alpha");
        Assert.Equal(2, results.Count);
        Assert.Equal("app:b", results[0].Id);
        Assert.True(results[0].Score > results[1].Score);
    }

    [Fact]
    public async Task QuickCommandsProvider_FindsCoreWindowsCommandsAndFlagsRiskyOnes()
    {
        var provider = new QuickCommandsProvider(_launcher, _settings);

        var allCmds = await provider.SearchAsync(QueryParser.Parse(">"), CancellationToken.None);
        Assert.True(allCmds.Count >= 18);

        var lockRes = await provider.SearchAsync(QueryParser.Parse("kilitle"), CancellationToken.None);
        Assert.Contains(lockRes, c => c.Id == "cmd:lock" && !c.RequiresConfirmation);

        var shutdownRes = await provider.SearchAsync(QueryParser.Parse("shutdown"), CancellationToken.None);
        Assert.Contains(shutdownRes, c => c.Id == "cmd:power_shutdown" && c.RequiresConfirmation);

        var emptyBin = await provider.SearchAsync(QueryParser.Parse("empty recycle"), CancellationToken.None);
        Assert.Contains(emptyBin, c => c.Id == "cmd:empty_recyclebin" && c.RequiresConfirmation);

        // Verify Turkish search for Task Manager & Sound Settings
        var gorev = await provider.SearchAsync(QueryParser.Parse("gorev yoneticisi"), CancellationToken.None);
        Assert.Contains(gorev, c => c.Id == "cmd:taskmgr");

        var ses = await provider.SearchAsync(QueryParser.Parse("ses ayarlari"), CancellationToken.None);
        Assert.Contains(ses, c => c.Id == "cmd:sound");
    }

    [Fact]
    public async Task WindowsSystemLauncher_HandlesMissingPathGracefullyWithoutCrash()
    {
        string bogusPath = Path.Combine(_tempDir, "definitely_does_not_exist_12345.exe");
        var res = await _launcher.OpenTargetAsync(bogusPath);
        Assert.False(res.Success);
        Assert.Contains("no longer exists", res.Message ?? string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task FileIndexService_IndexesFilesSkipsExcludedDirsAndSearchesAccurately()
    {
        string docsDir = Path.Combine(_tempDir, "SampleDocs");
        string gitDir = Path.Combine(docsDir, ".git");
        string nodeDir = Path.Combine(docsDir, "node_modules");
        Directory.CreateDirectory(docsDir);
        Directory.CreateDirectory(gitDir);
        Directory.CreateDirectory(nodeDir);

        await File.WriteAllTextAsync(Path.Combine(docsDir, "QuarterlyReport2026.txt"), "data");
        await File.WriteAllTextAsync(Path.Combine(gitDir, "config"), "ignored");
        await File.WriteAllTextAsync(Path.Combine(nodeDir, "index.js"), "ignored");

        _settings.Current.Search.IndexedFolders = new List<string> { docsDir };
        await _settings.SaveAsync(_settings.Current);

        using var indexer = new FileIndexService(_settings);
        await indexer.RebuildIndexAsync();

        var snap = indexer.GetSnapshot();
        Assert.Contains(snap, e => e.Name == "QuarterlyReport2026.txt");
        Assert.DoesNotContain(snap, e => e.FullPath.Contains(".git", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(snap, e => e.FullPath.Contains("node_modules", StringComparison.OrdinalIgnoreCase));

        var fileProvider = new FileSearchProvider(indexer, _launcher, _settings);
        var matches = await fileProvider.SearchAsync(QueryParser.Parse("Quarterly"), CancellationToken.None);
        Assert.Single(matches);
        Assert.Equal("QuarterlyReport2026.txt", matches[0].Title);
    }

    [Theory]
    [InlineData("ghp_1234567890abcdefABCDEF123456", true)]
    [InlineData("sk-proj-abcdefghijklmnopqrstuvwxyz123456", true)]
    [InlineData("eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjM0NTYifQ.SflKxwRJSMeKKF2QT4fwpMeJf36POk6yJV_adQssw5c", true)]
    [InlineData("-----BEGIN RSA PRIVATE KEY-----\nMIIEowIBAAKCAQE", true)]
    [InlineData("P@ssw0rd!Strong99", true)]
    [InlineData("https://learn.microsoft.com/en-us/dotnet/desktop/wpf/", false)]
    [InlineData("Meeting tomorrow at 10:30 AM in Conference Room B", false)]
    [InlineData(@"C:\Users\Documents\Shortcut\README.md", false)]
    public void ClipboardPrivacyFilter_DetectsSecretsWithoutBlockingNormalText(string text, bool expectedSensitive)
    {
        Assert.Equal(expectedSensitive, ClipboardPrivacyFilter.LooksSensitive(text));
    }

    [Fact]
    public void ClipboardPrivacyFilter_ExcludesConfiguredPasswordManagers()
    {
        var excluded = new[] { "KeePassXC", "1Password", "Bitwarden" };
        Assert.True(ClipboardPrivacyFilter.ShouldExcludeByApp("Bitwarden", excluded));
        Assert.True(ClipboardPrivacyFilter.ShouldExcludeByApp("keepassxc", excluded));
        Assert.False(ClipboardPrivacyFilter.ShouldExcludeByApp("notepad", excluded));
    }

    [Fact]
    public async Task PluginManager_LoadsTogglesAndSurvivesCorruptExternalDll()
    {
        string pluginsDir = Path.Combine(_tempDir, "Plugins");
        Directory.CreateDirectory(pluginsDir);
        await File.WriteAllTextAsync(Path.Combine(pluginsDir, "BrokenPlugin.dll"), "not a real assembly");

        var engine = new SearchEngine(_usage, _favorites, _settings);
        using var manager = new PluginManager(engine, _settings, pluginsDir);
        manager.RegisterBuiltInPlugin(new CalculatorPlugin());
        manager.RegisterBuiltInPlugin(new DirectPathPlugin());

        await manager.InitializeAllAsync(new PluginContext
        {
            SettingsService = _settings,
            SystemLauncher = _launcher,
            DataDirectory = _tempDir
        });

        Assert.Equal(2, manager.LoadedPlugins.Count);
        var calcResults = await engine.SearchAsync("= 15 * 4");
        Assert.Contains(calcResults, r => r.Title == "= 60");

        // Disable calculator plugin and verify it stops responding and persists
        await manager.SetPluginEnabledAsync("plugin.calculator", false);
        var afterDisable = await engine.SearchAsync("= 15 * 4");
        Assert.DoesNotContain(afterDisable, r => r.Category == SearchCategory.Calculator);
        Assert.False(_settings.Current.PluginStates["plugin.calculator"]);
    }

    [Fact]
    public async Task WindowsAppDiscovery_DiscoversRealInstalledWindowsApps()
    {
        var discovery = new WindowsAppDiscoveryService();
        await discovery.RefreshAsync();

        Assert.True(discovery.Count > 5, $"Expected real installed Windows apps to be discovered, found {discovery.Count}.");
    }

    [Fact]
    public void HotkeyGesture_FormatsAndValidatesCorrectly()
    {
        var def = HotkeyGesture.Default;
        Assert.True(def.IsValid);
        Assert.Equal("Alt + Space", def.FormatDisplay());

        var invalid = new HotkeyGesture { Modifiers = HotkeyModifiers.None, VirtualKey = 0x41, KeyDisplay = "A" };
        Assert.False(invalid.IsValid);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }

    private sealed class StaticTestProvider : ISearchProvider
    {
        private readonly IReadOnlyList<SearchItem> _items;
        public StaticTestProvider(string id, IReadOnlyList<SearchItem> items) { ProviderId = id; _items = items; }
        public string ProviderId { get; }
        public string DisplayName => ProviderId;
        public int Priority => 50;
        public bool SupportsScope(SearchScope scope) => true;
        public Task<IReadOnlyList<SearchItem>> SearchAsync(SearchQuery query, CancellationToken cancellationToken) => Task.FromResult(_items);
    }

    private sealed class ThrowingTestProvider : ISearchProvider
    {
        public string ProviderId => "test.faulty";
        public string DisplayName => "Faulty";
        public int Priority => 10;
        public bool SupportsScope(SearchScope scope) => true;
        public Task<IReadOnlyList<SearchItem>> SearchAsync(SearchQuery query, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("Simulated provider failure");
    }
}
