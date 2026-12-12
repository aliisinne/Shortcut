using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;
using Shortcut.Core.Search;

namespace Shortcut.Infrastructure.Providers;

public sealed class FavoritesSearchProvider : ISearchProvider
{
    private readonly IFavoritesRepository _favoritesRepository;
    private readonly ISystemLauncher _launcher;
    private readonly ISettingsService _settingsService;
    private readonly QuickCommandsProvider _commandsProvider;

    public FavoritesSearchProvider(
        IFavoritesRepository favoritesRepository,
        ISystemLauncher launcher,
        ISettingsService settingsService,
        QuickCommandsProvider commandsProvider)
    {
        _favoritesRepository = favoritesRepository;
        _launcher = launcher;
        _settingsService = settingsService;
        _commandsProvider = commandsProvider;
    }

    public string ProviderId => "builtin.favorites";
    public string DisplayName => "Favorites";
    public int Priority => 95;

    public bool SupportsScope(SearchScope scope) =>
        scope is SearchScope.All or SearchScope.Favorites;

    public async Task<IReadOnlyList<SearchItem>> SearchAsync(SearchQuery query, CancellationToken cancellationToken)
    {
        var settings = _settingsService.Current;
        if (query.IsEmpty && !settings.Search.ShowFavoritesOnEmptyQuery)
        {
            return Array.Empty<SearchItem>();
        }

        var favorites = await _favoritesRepository.GetAllAsync(cancellationToken).ConfigureAwait(false);
        if (favorites.Count == 0) return Array.Empty<SearchItem>();

        var results = new List<SearchItem>();
        for (int i = 0; i < favorites.Count; i++)
        {
            var fav = favorites[i];
            if (query.IsEmpty || (query.Scope == SearchScope.Favorites && !query.HasSearchTerms))
            {
                results.Add(BuildSearchItem(fav, 500 - (i * 10), Array.Empty<int>()));
            }
            else if (query.HasSearchTerms)
            {
                var match = FuzzyMatcher.Match(query.SearchText, fav.Title, settings.Search.EnableFuzzyTypoTolerance);
                if (match.IsMatch)
                {
                    results.Add(BuildSearchItem(fav, match.Score + 40, match.MatchedIndices));
                }
            }
        }

        return results;
    }

    private SearchItem BuildSearchItem(FavoriteEntry fav, double score, IReadOnlyList<int> matchIndices)
    {
        Func<CancellationToken, Task<ExecutionResult>> executor;

        // If this favorite is a built-in command, delegate to the real command action!
        var matchingCmd = fav.Category == SearchCategory.Command
            ? _commandsProvider.AllCommands.FirstOrDefault(c => c.Id.Equals(fav.ItemId, StringComparison.OrdinalIgnoreCase))
            : null;

        if (matchingCmd?.ExecuteAsync is not null)
        {
            executor = matchingCmd.ExecuteAsync;
        }
        else
        {
            executor = ct => _launcher.OpenTargetAsync(fav.Target, fav.Arguments, false, ct);
        }

        var secondary = new List<SearchAction>();
        if (!string.IsNullOrWhiteSpace(fav.Target) && (File.Exists(fav.Target) || Directory.Exists(fav.Target)))
        {
            secondary.Add(new SearchAction
            {
                Id = "reveal",
                Label = "Open containing folder",
                ShortcutHint = "Ctrl+Shift+Enter",
                Glyph = "\uE838",
                ExecuteAsync = ct => _launcher.RevealInExplorerAsync(fav.Target, ct)
            });
        }

        return new SearchItem
        {
            Id = fav.ItemId,
            Title = fav.Title,
            Subtitle = string.IsNullOrWhiteSpace(fav.Subtitle) ? fav.Target : fav.Subtitle,
            Category = fav.Category,
            CategoryLabel = "Favorite",
            Target = fav.Target,
            Arguments = fav.Arguments,
            IconPath = fav.IconPath,
            Glyph = fav.Glyph ?? "\uE734", // FavoriteStar
            ProviderId = ProviderId,
            CanPin = true,
            IsFavorite = true,
            BasePriority = 90,
            Score = score,
            TitleMatchIndices = matchIndices,
            ExecuteAsync = executor,
            SecondaryActions = secondary
        };
    }
}
