using Shortcut.Core.Models;

namespace Shortcut.Core.Search;

public static class QueryParser
{
    public static SearchQuery Parse(string? rawInput)
    {
        string raw = rawInput ?? string.Empty;
        string trimmedStart = raw.TrimStart();

        if (string.IsNullOrEmpty(trimmedStart))
        {
            return new SearchQuery(raw, string.Empty, SearchScope.All, null);
        }

        if (trimmedStart.StartsWith('>'))
        {
            return new SearchQuery(raw, trimmedStart[1..].Trim(), SearchScope.Commands, ">");
        }

        if (trimmedStart.StartsWith('='))
        {
            return new SearchQuery(raw, trimmedStart[1..].Trim(), SearchScope.Calculator, "=");
        }

        if (TryStripPrefix(trimmedStart, "cb ", out string cbText) ||
            TryStripPrefix(trimmedStart, "clip ", out cbText) ||
            string.Equals(trimmedStart, "cb", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmedStart, "clip", StringComparison.OrdinalIgnoreCase))
        {
            return new SearchQuery(raw, cbText, SearchScope.Clipboard, "cb");
        }

        if (TryStripPrefix(trimmedStart, "f ", out string fileText) ||
            TryStripPrefix(trimmedStart, "file ", out fileText))
        {
            return new SearchQuery(raw, fileText, SearchScope.Files, "f");
        }

        if (TryStripPrefix(trimmedStart, "fav ", out string favText) ||
            string.Equals(trimmedStart, "fav", StringComparison.OrdinalIgnoreCase))
        {
            return new SearchQuery(raw, favText, SearchScope.Favorites, "fav");
        }

        if (TryStripPrefix(trimmedStart, "app ", out string appText))
        {
            return new SearchQuery(raw, appText, SearchScope.Applications, "app");
        }

        return new SearchQuery(raw, trimmedStart.Trim(), SearchScope.All, null);
    }

    private static bool TryStripPrefix(string input, string prefix, out string remainder)
    {
        if (input.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            remainder = input[prefix.Length..].Trim();
            return true;
        }

        remainder = string.Empty;
        return false;
    }
}
