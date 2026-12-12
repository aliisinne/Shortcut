using Shortcut.Core.Models;

namespace Shortcut.Core.Abstractions;

public interface ISearchProvider
{
    string ProviderId { get; }
    string DisplayName { get; }
    int Priority { get; }
    bool SupportsScope(SearchScope scope);
    Task<IReadOnlyList<SearchItem>> SearchAsync(SearchQuery query, CancellationToken cancellationToken);
}

public interface IShortcutPlugin : IDisposable
{
    PluginInfo Metadata { get; }
    Task InitializeAsync(PluginContext context, CancellationToken cancellationToken);
    IReadOnlyList<ISearchProvider> CreateProviders();
}

public sealed class PluginContext
{
    public required ISettingsService SettingsService { get; init; }
    public required ISystemLauncher SystemLauncher { get; init; }
    public required string DataDirectory { get; init; }
}

public interface ISettingsService
{
    AppSettings Current { get; }
    string SettingsFilePath { get; }
    event EventHandler<AppSettings>? SettingsChanged;
    Task LoadAsync(CancellationToken cancellationToken = default);
    Task SaveAsync(AppSettings settings, CancellationToken cancellationToken = default);
    Task ResetToDefaultsAsync(CancellationToken cancellationToken = default);
}

public interface IUsageRepository
{
    Task RecordUsageAsync(string itemId, CancellationToken cancellationToken = default);
    Task<IReadOnlyDictionary<string, UsageRecord>> GetAllUsageAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<UsageRecord>> GetTopRecentAsync(int limit, CancellationToken cancellationToken = default);
    Task ClearAllAsync(CancellationToken cancellationToken = default);
}

public interface IFavoritesRepository
{
    Task<IReadOnlyList<FavoriteEntry>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<bool> IsFavoriteAsync(string itemId, CancellationToken cancellationToken = default);
    Task AddOrUpdateAsync(FavoriteEntry entry, CancellationToken cancellationToken = default);
    Task RemoveAsync(string itemId, CancellationToken cancellationToken = default);
    Task ReorderAsync(IReadOnlyList<string> orderedItemIds, CancellationToken cancellationToken = default);
}

public interface IClipboardRepository
{
    Task<ClipboardEntry?> AddOrTouchAsync(string content, string? sourceApp, int maxItems, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ClipboardEntry>> GetRecentAsync(int limit = 100, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ClipboardEntry>> SearchAsync(string query, int limit = 50, CancellationToken cancellationToken = default);
    Task SetPinnedAsync(long id, bool isPinned, CancellationToken cancellationToken = default);
    Task DeleteAsync(long id, CancellationToken cancellationToken = default);
    Task ClearAsync(bool keepPinned = true, CancellationToken cancellationToken = default);
    Task PruneOlderThanAsync(int retentionDays, CancellationToken cancellationToken = default);
}

public interface ISystemLauncher
{
    Task<ExecutionResult> OpenTargetAsync(string target, string? arguments = null, bool runAsAdmin = false, CancellationToken cancellationToken = default);
    Task<ExecutionResult> RevealInExplorerAsync(string path, CancellationToken cancellationToken = default);
    Task<ExecutionResult> CopyTextToClipboardAsync(string text, CancellationToken cancellationToken = default);
    Task<ExecutionResult> LockWorkstationAsync(CancellationToken cancellationToken = default);
    Task<ExecutionResult> EmptyRecycleBinAsync(CancellationToken cancellationToken = default);
    Task<ExecutionResult> ExecutePowerActionAsync(PowerAction action, CancellationToken cancellationToken = default);
}

public enum PowerAction
{
    Sleep,
    SignOut,
    Restart,
    Shutdown
}
