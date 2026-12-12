using Shortcut.Core.Models;
using Shortcut.Infrastructure.Data;

namespace Shortcut.Tests;

public sealed class SqliteRepositoriesTests : IDisposable
{
    private readonly string _tempDir;
    private readonly string _dbPath;

    public SqliteRepositoriesTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "Shortcut_Tests_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
        _dbPath = Path.Combine(_tempDir, "test.db");
    }

    [Fact]
    public async Task UsageRepository_PersistsAcrossAppRestartAndClearsCleanly()
    {
        var db1 = new SqliteDatabase(_dbPath);
        await db1.InitializeAsync();
        var repo1 = new UsageRepository(db1);

        await repo1.RecordUsageAsync("app:notepad");
        await repo1.RecordUsageAsync("app:notepad");
        await repo1.RecordUsageAsync("app:calc");

        // Simulate restart with fresh SqliteDatabase & UsageRepository
        var db2 = new SqliteDatabase(_dbPath);
        var repo2 = new UsageRepository(db2);
        var all = await repo2.GetAllUsageAsync();

        Assert.Equal(2, all["app:notepad"].UseCount);
        Assert.Equal(1, all["app:calc"].UseCount);

        await repo2.ClearAllAsync();
        var afterClear = await repo2.GetAllUsageAsync();
        Assert.Empty(afterClear);
    }

    [Fact]
    public async Task FavoritesRepository_SupportsCrudReorderAndRestartPersistence()
    {
        var db = new SqliteDatabase(_dbPath);
        await db.InitializeAsync();
        var repo = new FavoritesRepository(db);

        await repo.AddOrUpdateAsync(new FavoriteEntry { ItemId = "a", Title = "Alpha", Category = SearchCategory.Application, Target = "a.exe" });
        await repo.AddOrUpdateAsync(new FavoriteEntry { ItemId = "b", Title = "Beta", Category = SearchCategory.Folder, Target = @"C:\Temp" });
        await repo.AddOrUpdateAsync(new FavoriteEntry { ItemId = "c", Title = "Gamma", Category = SearchCategory.Command, Target = "cmd:lock" });

        await repo.ReorderAsync(new[] { "c", "a", "b" });

        // Fresh instance to verify SQLite persistence
        var repoAfterRestart = new FavoritesRepository(new SqliteDatabase(_dbPath));
        var list = await repoAfterRestart.GetAllAsync();

        Assert.Equal(new[] { "c", "a", "b" }, list.Select(x => x.ItemId).ToArray());
        Assert.True(await repoAfterRestart.IsFavoriteAsync("a"));

        await repoAfterRestart.RemoveAsync("a");
        Assert.False(await repoAfterRestart.IsFavoriteAsync("a"));
        Assert.Equal(2, (await repoAfterRestart.GetAllAsync()).Count);
    }

    [Fact]
    public async Task ClipboardRepository_DeduplicatesSearchesPinsAndPrunes()
    {
        var db = new SqliteDatabase(_dbPath);
        await db.InitializeAsync();
        var repo = new ClipboardRepository(db);

        var e1 = await repo.AddOrTouchAsync("Hello Shortcut world", "Notepad", maxItems: 50);
        var e2 = await repo.AddOrTouchAsync("Meeting notes for Friday release", "Code", maxItems: 50);
        var e1Dup = await repo.AddOrTouchAsync("Hello Shortcut world", "Edge", maxItems: 50);

        Assert.NotNull(e1);
        Assert.NotNull(e2);
        Assert.NotNull(e1Dup);
        Assert.Equal(e1!.Id, e1Dup!.Id); // Deduplicated via SHA-256 content hash!

        var search = await repo.SearchAsync("Friday");
        Assert.Single(search);
        Assert.Equal(e2!.Id, search[0].Id);

        // Pin e2, then clear unpinned -> only e2 survives
        await repo.SetPinnedAsync(e2.Id, true);
        await repo.ClearAsync(keepPinned: true);

        var remaining = await repo.GetRecentAsync();
        Assert.Single(remaining);
        Assert.True(remaining[0].IsPinned);
        Assert.Equal(e2.Id, remaining[0].Id);

        // Clear all removes pinned too
        await repo.ClearAsync(keepPinned: false);
        Assert.Empty(await repo.GetRecentAsync());
    }

    [Fact]
    public async Task SettingsService_PersistsAndRecoversFromCorruptedFile()
    {
        string settingsFile = Path.Combine(_tempDir, "settings.json");
        var svc1 = new SettingsService(settingsFile);
        await svc1.LoadAsync();

        svc1.Current.ThemeMode = AppThemeMode.Dark;
        svc1.Current.Search.MaxResults = 18;
        svc1.Current.Clipboard.MaxHistoryItems = 250;
        await svc1.SaveAsync(svc1.Current);

        // Fresh load simulates app restart
        var svc2 = new SettingsService(settingsFile);
        await svc2.LoadAsync();
        Assert.Equal(AppThemeMode.Dark, svc2.Current.ThemeMode);
        Assert.Equal(18, svc2.Current.Search.MaxResults);
        Assert.Equal(250, svc2.Current.Clipboard.MaxHistoryItems);

        // Corrupt JSON file and verify graceful recovery
        await File.WriteAllTextAsync(settingsFile, "{ invalid json !!!");
        var svc3 = new SettingsService(settingsFile);
        await svc3.LoadAsync();
        Assert.Equal(AppThemeMode.System, svc3.Current.ThemeMode);
        Assert.True(svc3.Current.LauncherHotkey.IsValid);
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
