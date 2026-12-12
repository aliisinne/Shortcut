using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;

namespace Shortcut.Core.Plugins;

public sealed class DirectPathPlugin : IShortcutPlugin
{
    private ISystemLauncher? _launcher;

    public PluginInfo Metadata { get; } = new()
    {
        Id = "plugin.directpath",
        Name = "Direct Path & URL",
        Version = "1.0.0",
        Description = "Opens filesystem paths (C:\\..., %APPDATA%) and web URLs directly from the launcher.",
        Author = "Shortcut",
        IsBuiltIn = true,
        IsEnabled = true
    };

    public Task InitializeAsync(PluginContext context, CancellationToken cancellationToken)
    {
        _launcher = context.SystemLauncher;
        return Task.CompletedTask;
    }

    public IReadOnlyList<ISearchProvider> CreateProviders() =>
        new ISearchProvider[] { new DirectPathProvider(() => _launcher) };

    public void Dispose() { }

    private sealed class DirectPathProvider : ISearchProvider
    {
        private readonly Func<ISystemLauncher?> _launcherFactory;

        public DirectPathProvider(Func<ISystemLauncher?> launcherFactory)
        {
            _launcherFactory = launcherFactory;
        }

        public string ProviderId => "plugin.directpath";
        public string DisplayName => "Direct Path & URL";
        public int Priority => 95;

        public bool SupportsScope(SearchScope scope) => scope is SearchScope.All or SearchScope.Files;

        public Task<IReadOnlyList<SearchItem>> SearchAsync(SearchQuery query, CancellationToken cancellationToken)
        {
            string raw = query.SearchText.Trim().Trim('"');
            if (string.IsNullOrWhiteSpace(raw))
            {
                return Task.FromResult<IReadOnlyList<SearchItem>>(Array.Empty<SearchItem>());
            }

            // Check HTTP/HTTPS URL
            if ((raw.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
                 raw.StartsWith("http://", StringComparison.OrdinalIgnoreCase)) &&
                Uri.TryCreate(raw, UriKind.Absolute, out Uri? uri))
            {
                var urlItem = new SearchItem
                {
                    Id = $"url:{uri.AbsoluteUri}",
                    Title = $"Open {uri.Host}",
                    Subtitle = uri.AbsoluteUri,
                    Category = SearchCategory.Web,
                    CategoryLabel = "URL",
                    Target = uri.AbsoluteUri,
                    Glyph = "\uE774", // Globe
                    ProviderId = ProviderId,
                    CanPin = true,
                    Score = 980,
                    ExecuteAsync = ct => _launcherFactory()?.OpenTargetAsync(uri.AbsoluteUri, null, false, ct)
                        ?? Task.FromResult(ExecutionResult.Fail("Launcher unavailable"))
                };
                return Task.FromResult<IReadOnlyList<SearchItem>>(new[] { urlItem });
            }

            // Expand environment variables like %APPDATA% or %TEMP%
            string expanded = raw.Contains('%') ? Environment.ExpandEnvironmentVariables(raw) : raw;

            bool looksLikePath =
                (expanded.Length >= 3 && char.IsLetter(expanded[0]) && expanded[1] == ':' && (expanded[2] == '\\' || expanded[2] == '/')) ||
                expanded.StartsWith(@"\\", StringComparison.Ordinal);

            if (!looksLikePath)
            {
                return Task.FromResult<IReadOnlyList<SearchItem>>(Array.Empty<SearchItem>());
            }

            string normalized = expanded.Replace('/', '\\');
            if (Directory.Exists(normalized))
            {
                var dirItem = new SearchItem
                {
                    Id = $"folder:{normalized}",
                    Title = Path.GetFileName(normalized.TrimEnd('\\')) is { Length: > 0 } name ? name : normalized,
                    Subtitle = normalized,
                    Category = SearchCategory.Folder,
                    CategoryLabel = "Folder",
                    Target = normalized,
                    IconPath = normalized,
                    Glyph = "\uE8B7",
                    ProviderId = ProviderId,
                    CanPin = true,
                    Score = 1020,
                    ExecuteAsync = ct => _launcherFactory()?.OpenTargetAsync(normalized, null, false, ct)
                        ?? Task.FromResult(ExecutionResult.Fail("Launcher unavailable"))
                };
                return Task.FromResult<IReadOnlyList<SearchItem>>(new[] { dirItem });
            }

            if (File.Exists(normalized))
            {
                var fileItem = new SearchItem
                {
                    Id = $"file:{normalized}",
                    Title = Path.GetFileName(normalized),
                    Subtitle = normalized,
                    Category = SearchCategory.File,
                    CategoryLabel = "File",
                    Target = normalized,
                    IconPath = normalized,
                    Glyph = "\uE8A5",
                    ProviderId = ProviderId,
                    CanPin = true,
                    Score = 1020,
                    ExecuteAsync = ct => _launcherFactory()?.OpenTargetAsync(normalized, null, false, ct)
                        ?? Task.FromResult(ExecutionResult.Fail("Launcher unavailable")),
                    SecondaryActions = new[]
                    {
                        new SearchAction
                        {
                            Id = "reveal",
                            Label = "Open containing folder",
                            ShortcutHint = "Ctrl+Shift+Enter",
                            Glyph = "\uE838",
                            ExecuteAsync = ct => _launcherFactory()?.RevealInExplorerAsync(normalized, ct)
                                ?? Task.FromResult(ExecutionResult.Fail("Launcher unavailable"))
                        }
                    }
                };
                return Task.FromResult<IReadOnlyList<SearchItem>>(new[] { fileItem });
            }

            return Task.FromResult<IReadOnlyList<SearchItem>>(Array.Empty<SearchItem>());
        }
    }
}
