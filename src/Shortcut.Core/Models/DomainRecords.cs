namespace Shortcut.Core.Models;

public sealed record SearchQuery(
    string RawText,
    string SearchText,
    SearchScope Scope,
    string? ActivePrefix)
{
    public bool IsEmpty => string.IsNullOrWhiteSpace(RawText);
    public bool HasSearchTerms => !string.IsNullOrWhiteSpace(SearchText);
}

public sealed class ClipboardEntry
{
    public long Id { get; set; }
    public required string Content { get; set; }
    public required string Preview { get; set; }
    public required string ContentHash { get; set; }
    public string? SourceApp { get; set; }
    public DateTimeOffset CapturedAt { get; set; }
    public bool IsPinned { get; set; }
    public int CharCount { get; set; }
}

public sealed class FavoriteEntry
{
    public required string ItemId { get; set; }
    public required string Title { get; set; }
    public string Subtitle { get; set; } = string.Empty;
    public SearchCategory Category { get; set; }
    public string Target { get; set; } = string.Empty;
    public string? Arguments { get; set; }
    public string? IconPath { get; set; }
    public string? Glyph { get; set; }
    public DateTimeOffset AddedAt { get; set; }
    public int SortOrder { get; set; }
}

public sealed class UsageRecord
{
    public required string ItemId { get; set; }
    public int UseCount { get; set; }
    public DateTimeOffset LastUsedAt { get; set; }
}
