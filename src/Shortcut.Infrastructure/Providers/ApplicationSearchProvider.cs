using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;
using Shortcut.Core.Search;
using Shortcut.Infrastructure.Discovery;

namespace Shortcut.Infrastructure.Providers;

public sealed class ApplicationSearchProvider : ISearchProvider
{
    private readonly WindowsAppDiscoveryService _appDiscovery;
    private readonly ISystemLauncher _launcher;
    private readonly IUsageRepository _usageRepository;
    private readonly ISettingsService _settingsService;

    public ApplicationSearchProvider(
        WindowsAppDiscoveryService appDiscovery,
        ISystemLauncher launcher,
        IUsageRepository usageRepository,
        ISettingsService settingsService)
    {
        _appDiscovery = appDiscovery;
        _launcher = launcher;
        _usageRepository = usageRepository;
        _settingsService = settingsService;
    }

    public string ProviderId => "builtin.apps";
    public string DisplayName => "Applications";
    public int Priority => 90;

    public bool SupportsScope(SearchScope scope) =>
        scope is SearchScope.All or SearchScope.Applications;

    public async Task<IReadOnlyList<SearchItem>> SearchAsync(SearchQuery query, CancellationToken cancellationToken)
    {
        var apps = _appDiscovery.Applications;
        if (apps.Count == 0) return Array.Empty<SearchItem>();

        var settings = _settingsService.Current;

        if (query.IsEmpty)
        {
            if (!settings.Search.ShowRecentOnEmptyQuery)
            {
                return Array.Empty<SearchItem>();
            }

            var recentUsage = await _usageRepository.GetTopRecentAsync(8, cancellationToken).ConfigureAwait(false);
            if (recentUsage.Count == 0)
            {
                return Array.Empty<SearchItem>();
            }

            var appById = apps.ToDictionary(a => a.Id, StringComparer.OrdinalIgnoreCase);
            var recentItems = new List<SearchItem>();
            int rank = 0;
            foreach (var rec in recentUsage)
            {
                if (appById.TryGetValue(rec.ItemId, out var app))
                {
                    recentItems.Add(BuildSearchItem(app, 300 - (rank * 12), Array.Empty<int>(), "Recent App"));
                    rank++;
                }
            }
            return recentItems;
        }

        if (!query.HasSearchTerms && query.Scope == SearchScope.Applications)
        {
            return apps.Take(20).Select(a => BuildSearchItem(a, 500, Array.Empty<int>())).ToList();
        }

        bool allowTypos = settings.Search.EnableFuzzyTypoTolerance;
        var results = new List<SearchItem>();

        foreach (var app in apps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var match = FuzzyMatcher.MatchAcrossFields(query.SearchText, app.Name, null, app.Keywords, allowTypos);
            if (match.IsMatch)
            {
                results.Add(BuildSearchItem(app, match.Score, match.MatchedIndices));
            }
        }

        return results;
    }

    private SearchItem BuildSearchItem(DiscoveredApp app, double score, IReadOnlyList<int> matchIndices, string? categoryOverride = null)
    {
        var actions = new List<SearchAction>();
        if (!app.IsUwp)
        {
            actions.Add(new SearchAction
            {
                Id = "admin",
                Label = "Run as administrator",
                ShortcutHint = "Ctrl+Shift+Enter",
                Glyph = "\uE7EF",
                ExecuteAsync = ct => _launcher.OpenTargetAsync(app.Target, app.Arguments, runAsAdmin: true, ct)
            });

            string revealPath = !string.IsNullOrWhiteSpace(app.IconPath) && File.Exists(app.IconPath)
                ? app.IconPath
                : app.Target;

            if (File.Exists(revealPath))
            {
                actions.Add(new SearchAction
                {
                    Id = "reveal",
                    Label = "Open file location",
                    ShortcutHint = "Ctrl+O",
                    Glyph = "\uE838",
                    ExecuteAsync = ct => _launcher.RevealInExplorerAsync(revealPath, ct)
                });
            }
        }

        actions.Add(new SearchAction
        {
            Id = "copy_path",
            Label = "Copy target path",
            ShortcutHint = "Ctrl+C",
            Glyph = "\uE8C8",
            ExecuteAsync = ct => _launcher.CopyTextToClipboardAsync(app.Target, ct)
        });

        return new SearchItem
        {
            Id = app.Id,
            Title = app.Name,
            Subtitle = app.Subtitle,
            Category = SearchCategory.Application,
            CategoryLabel = categoryOverride ?? "Application",
            Target = app.Target,
            Arguments = app.Arguments,
            IconPath = app.IconPath,
            Glyph = "\uE71D", // AllApps glyph
            Keywords = app.Keywords,
            ProviderId = ProviderId,
            CanPin = true,
            BasePriority = 125,
            Score = score,
            TitleMatchIndices = matchIndices,
            ExecuteAsync = ct => _launcher.OpenTargetAsync(app.Target, app.Arguments, runAsAdmin: false, ct),
            SecondaryActions = actions
        };
    }
}
