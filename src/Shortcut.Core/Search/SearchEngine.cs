using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;

namespace Shortcut.Core.Search;

public sealed class SearchEngine
{
    private readonly List<ISearchProvider> _providers = new();
    private readonly IUsageRepository _usageRepository;
    private readonly IFavoritesRepository _favoritesRepository;
    private readonly ISettingsService _settingsService;
    private readonly object _lock = new();

    public SearchEngine(
        IUsageRepository usageRepository,
        IFavoritesRepository favoritesRepository,
        ISettingsService settingsService)
    {
        _usageRepository = usageRepository;
        _favoritesRepository = favoritesRepository;
        _settingsService = settingsService;
    }

    public void RegisterProvider(ISearchProvider provider)
    {
        lock (_lock)
        {
            if (_providers.Any(p => p.ProviderId.Equals(provider.ProviderId, StringComparison.OrdinalIgnoreCase)))
            {
                return;
            }
            _providers.Add(provider);
        }
    }

    public void UnregisterProvider(string providerId)
    {
        lock (_lock)
        {
            _providers.RemoveAll(p => p.ProviderId.Equals(providerId, StringComparison.OrdinalIgnoreCase));
        }
    }

    public IReadOnlyList<ISearchProvider> GetProviders()
    {
        lock (_lock)
        {
            return _providers.ToList();
        }
    }

    public async Task<IReadOnlyList<SearchItem>> SearchAsync(string rawQuery, CancellationToken cancellationToken = default)
    {
        var query = QueryParser.Parse(rawQuery);
        var settings = _settingsService.Current;

        IReadOnlyList<ISearchProvider> activeProviders;
        lock (_lock)
        {
            activeProviders = _providers
                .Where(p => p.SupportsScope(query.Scope) && IsProviderEnabled(p, settings))
                .ToList();
        }

        var usageTask = _usageRepository.GetAllUsageAsync(cancellationToken);
        var favTask = _favoritesRepository.GetAllAsync(cancellationToken);

        var providerTasks = activeProviders
            .Select(async provider =>
            {
                try
                {
                    return await provider.SearchAsync(query, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch
                {
                    return Array.Empty<SearchItem>();
                }
            })
            .ToArray();

        await Task.WhenAll(usageTask, favTask).ConfigureAwait(false);
        var providerResults = await Task.WhenAll(providerTasks).ConfigureAwait(false);

        cancellationToken.ThrowIfCancellationRequested();

        var usageMap = usageTask.Result;
        var favorites = favTask.Result;
        var favoriteIds = new HashSet<string>(favorites.Select(f => f.ItemId), StringComparer.OrdinalIgnoreCase);

        var deduped = new Dictionary<string, SearchItem>(StringComparer.OrdinalIgnoreCase);
        DateTimeOffset now = DateTimeOffset.UtcNow;

        foreach (var batch in providerResults)
        {
            foreach (var item in batch)
            {
                bool isFav = favoriteIds.Contains(item.Id);
                usageMap.TryGetValue(item.Id, out var usage);

                double frecencyBoost = ComputeFrecencyBoost(usage, now);
                double favoriteBoost = isFav ? (query.IsEmpty ? 450 : 95) : 0;

                double finalScore = item.Score + item.BasePriority + frecencyBoost + favoriteBoost;

                var enriched = item.CloneForResult(
                    score: finalScore,
                    matchIndices: item.TitleMatchIndices,
                    isFavorite: isFav,
                    useCount: usage?.UseCount ?? 0,
                    lastUsedAt: usage?.LastUsedAt);

                if (!deduped.TryGetValue(enriched.Id, out var existing) || enriched.Score > existing.Score)
                {
                    deduped[enriched.Id] = enriched;
                }
            }
        }

        int maxResults = Math.Clamp(settings.Search.MaxResults, 5, 50);
        if (query.Scope is SearchScope.Clipboard or SearchScope.Commands or SearchScope.Favorites)
        {
            maxResults = Math.Max(maxResults, 20);
        }

        return deduped.Values
            .OrderByDescending(i => i.Score)
            .ThenBy(i => i.Title, StringComparer.CurrentCultureIgnoreCase)
            .Take(maxResults)
            .ToList();
    }

    public static double ComputeFrecencyBoost(UsageRecord? usage, DateTimeOffset now)
    {
        if (usage is null || usage.UseCount <= 0)
        {
            return 0;
        }

        double hoursSince = Math.Max(0, (now - usage.LastUsedAt).TotalHours);
        double recencyMultiplier = hoursSince switch
        {
            <= 1 => 1.5,
            <= 24 => 1.25,
            <= 24 * 7 => 1.0,
            <= 24 * 30 => 0.7,
            _ => 0.4
        };

        // Logarithmic frequency scaling so frequent items win without drowning exact matches
        double freqScore = Math.Log2(usage.UseCount + 1) * 48.0;
        return Math.Min(freqScore * recencyMultiplier, 260.0);
    }

    private static bool IsProviderEnabled(ISearchProvider provider, AppSettings settings)
    {
        if (settings.PluginStates.TryGetValue(provider.ProviderId, out bool enabled) && !enabled)
        {
            return false;
        }

        return provider.ProviderId switch
        {
            "builtin.apps" => settings.Search.SearchApplications,
            "builtin.files" => settings.Search.SearchFilesAndFolders,
            "builtin.commands" => settings.Search.SearchCommands,
            "builtin.clipboard" => settings.Clipboard.Enabled,
            _ => true
        };
    }
}
