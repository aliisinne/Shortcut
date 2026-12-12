using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;
using Shortcut.Core.Search;
using Shortcut.Infrastructure.Discovery;

namespace Shortcut.Infrastructure.Providers;

public sealed class FileSearchProvider : ISearchProvider
{
    private readonly FileIndexService _fileIndex;
    private readonly ISystemLauncher _launcher;
    private readonly ISettingsService _settingsService;

    public FileSearchProvider(
        FileIndexService fileIndex,
        ISystemLauncher launcher,
        ISettingsService settingsService)
    {
        _fileIndex = fileIndex;
        _launcher = launcher;
        _settingsService = settingsService;
    }

    public string ProviderId => "builtin.files";
    public string DisplayName => "Files & Folders";
    public int Priority => 60;

    public bool SupportsScope(SearchScope scope) =>
        scope is SearchScope.All or SearchScope.Files;

    public Task<IReadOnlyList<SearchItem>> SearchAsync(SearchQuery query, CancellationToken cancellationToken)
    {
        if (query.IsEmpty || string.IsNullOrWhiteSpace(query.SearchText))
        {
            return Task.FromResult<IReadOnlyList<SearchItem>>(Array.Empty<SearchItem>());
        }

        // Wait until at least 2 characters in universal search so single-char queries stay focused on apps & commands
        if (query.Scope == SearchScope.All && query.SearchText.Length < 2)
        {
            return Task.FromResult<IReadOnlyList<SearchItem>>(Array.Empty<SearchItem>());
        }

        var snapshot = _fileIndex.GetSnapshot();
        if (snapshot.Length == 0)
        {
            return Task.FromResult<IReadOnlyList<SearchItem>>(Array.Empty<SearchItem>());
        }

        bool allowTypos = _settingsService.Current.Search.EnableFuzzyTypoTolerance && query.SearchText.Length >= 4;
        var scored = new List<(IndexedFileEntry Entry, double Score, IReadOnlyList<int> Indices)>(32);

        for (int i = 0; i < snapshot.Length; i++)
        {
            if ((i & 255) == 0) cancellationToken.ThrowIfCancellationRequested();

            var entry = snapshot[i];
            var match = FuzzyMatcher.Match(query.SearchText, entry.Name, allowTypos);
            if (!match.IsMatch) continue;

            // Slight preference for folders, recently modified files, and shallower paths
            double bonus = entry.IsDirectory ? 14 : 0;
            if ((DateTime.UtcNow - entry.LastWriteUtc).TotalDays <= 7)
            {
                bonus += 12;
            }
            int depth = entry.DirectoryPath.Count(c => c == '\\');
            double depthPenalty = Math.Min(Math.Max(0, depth - 3) * 14, 90);

            scored.Add((entry, match.Score + bonus - depthPenalty, match.MatchedIndices));
        }

        int cap = query.Scope == SearchScope.Files ? 25 : 10;
        var top = scored
            .OrderByDescending(x => x.Score)
            .Take(cap)
            .Select(x => BuildSearchItem(x.Entry, x.Score, x.Indices))
            .ToList();

        return Task.FromResult<IReadOnlyList<SearchItem>>(top);
    }

    private SearchItem BuildSearchItem(IndexedFileEntry entry, double score, IReadOnlyList<int> indices)
    {
        var actions = new List<SearchAction>
        {
            new()
            {
                Id = "reveal",
                Label = "Open containing folder",
                ShortcutHint = "Ctrl+Shift+Enter",
                Glyph = "\uE838",
                ExecuteAsync = ct => _launcher.RevealInExplorerAsync(entry.FullPath, ct)
            },
            new()
            {
                Id = "copy_path",
                Label = "Copy full path",
                ShortcutHint = "Ctrl+C",
                Glyph = "\uE8C8",
                ExecuteAsync = ct => _launcher.CopyTextToClipboardAsync(entry.FullPath, ct)
            }
        };

        return new SearchItem
        {
            Id = (entry.IsDirectory ? "folder:" : "file:") + entry.FullPath.ToLowerInvariant(),
            Title = entry.Name,
            Subtitle = entry.DirectoryPath,
            Category = entry.IsDirectory ? SearchCategory.Folder : SearchCategory.File,
            CategoryLabel = entry.IsDirectory ? "Folder" : (string.IsNullOrEmpty(entry.Extension) ? "File" : entry.Extension.TrimStart('.').ToUpperInvariant() + " File"),
            Target = entry.FullPath,
            IconPath = entry.FullPath,
            Glyph = entry.IsDirectory ? "\uE8B7" : "\uE8A5",
            ProviderId = ProviderId,
            CanPin = true,
            BasePriority = 20,
            Score = score,
            TitleMatchIndices = indices,
            ExecuteAsync = ct => _launcher.OpenTargetAsync(entry.FullPath, null, false, ct),
            SecondaryActions = actions
        };
    }
}
