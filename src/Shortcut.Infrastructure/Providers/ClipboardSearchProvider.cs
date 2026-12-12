using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;
using Shortcut.Core.Search;

namespace Shortcut.Infrastructure.Providers;

public sealed class ClipboardSearchProvider : ISearchProvider
{
    private readonly IClipboardRepository _clipboardRepository;
    private readonly ISystemLauncher _launcher;
    private readonly ISettingsService _settingsService;

    public ClipboardSearchProvider(
        IClipboardRepository clipboardRepository,
        ISystemLauncher launcher,
        ISettingsService settingsService)
    {
        _clipboardRepository = clipboardRepository;
        _launcher = launcher;
        _settingsService = settingsService;
    }

    public string ProviderId => "builtin.clipboard";
    public string DisplayName => "Clipboard History";
    public int Priority => 40;

    public bool SupportsScope(SearchScope scope) =>
        scope is SearchScope.All or SearchScope.Clipboard;

    public async Task<IReadOnlyList<SearchItem>> SearchAsync(SearchQuery query, CancellationToken cancellationToken)
    {
        var settings = _settingsService.Current;
        if (!settings.Clipboard.Enabled) return Array.Empty<SearchItem>();

        if (query.Scope == SearchScope.All)
        {
            if (query.IsEmpty || !settings.Search.SearchClipboardInUniversal || query.SearchText.Length < 3)
            {
                return Array.Empty<SearchItem>();
            }
        }

        IReadOnlyList<ClipboardEntry> entries = query.HasSearchTerms
            ? await _clipboardRepository.SearchAsync(query.SearchText, query.Scope == SearchScope.Clipboard ? 25 : 5, cancellationToken).ConfigureAwait(false)
            : await _clipboardRepository.GetRecentAsync(25, cancellationToken).ConfigureAwait(false);

        if (entries.Count == 0) return Array.Empty<SearchItem>();

        var results = new List<SearchItem>(entries.Count);
        for (int i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            double score;
            IReadOnlyList<int> matchIndices = Array.Empty<int>();

            if (!query.HasSearchTerms)
            {
                score = (entry.IsPinned ? 800 : 600) - (i * 5);
            }
            else
            {
                var match = FuzzyMatcher.Match(query.SearchText, entry.Preview, allowTypos: false);
                score = match.IsMatch ? match.Score * (query.Scope == SearchScope.Clipboard ? 1.0 : 0.72) : 340;
                matchIndices = match.MatchedIndices;
            }

            string sourceInfo = string.IsNullOrWhiteSpace(entry.SourceApp) ? "Clipboard" : entry.SourceApp;
            string pinPrefix = entry.IsPinned ? "Pinned • " : string.Empty;
            string relative = FormatRelativeTime(entry.CapturedAt);

            results.Add(new SearchItem
            {
                Id = $"clip:{entry.Id}",
                Title = entry.Preview,
                Subtitle = $"{pinPrefix}{sourceInfo} • {relative} • {entry.CharCount} chars — Enter to copy",
                Category = SearchCategory.Clipboard,
                CategoryLabel = "Clipboard",
                Target = entry.Content,
                Glyph = "\uE77F", // Paste/Clipboard glyph
                ProviderId = ProviderId,
                CanPin = false,
                BasePriority = query.Scope == SearchScope.Clipboard ? 100 : -40,
                Score = score,
                TitleMatchIndices = matchIndices,
                ExecuteAsync = ct => _launcher.CopyTextToClipboardAsync(entry.Content, ct)
            });
        }

        return results;
    }

    public static string FormatRelativeTime(DateTimeOffset timestamp)
    {
        var diff = DateTimeOffset.UtcNow - timestamp;
        if (diff.TotalSeconds < 60) return "Just now";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}m ago";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours}h ago";
        if (diff.TotalDays < 7) return $"{(int)diff.TotalDays}d ago";
        return timestamp.LocalDateTime.ToString("MMM d");
    }
}
