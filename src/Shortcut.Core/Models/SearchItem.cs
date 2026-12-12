namespace Shortcut.Core.Models;

public sealed class ExecutionResult
{
    public bool Success { get; init; }
    public string? Message { get; init; }
    public bool CloseLauncher { get; init; } = true;
    public string? CopyToClipboardText { get; init; }

    public static ExecutionResult Ok(string? message = null, bool closeLauncher = true, string? copyToClipboardText = null) =>
        new()
        {
            Success = true,
            Message = message,
            CloseLauncher = closeLauncher,
            CopyToClipboardText = copyToClipboardText
        };

    public static ExecutionResult Fail(string message, bool closeLauncher = false) =>
        new()
        {
            Success = false,
            Message = message,
            CloseLauncher = closeLauncher
        };
}

public sealed class SearchAction
{
    public required string Id { get; init; }
    public required string Label { get; init; }
    public string? ShortcutHint { get; init; }
    public string? Glyph { get; init; }
    public bool RequiresConfirmation { get; init; }
    public string? ConfirmationTitle { get; init; }
    public string? ConfirmationMessage { get; init; }
    public required Func<CancellationToken, Task<ExecutionResult>> ExecuteAsync { get; init; }
}

public sealed class SearchItem
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public string Subtitle { get; init; } = string.Empty;
    public SearchCategory Category { get; init; }
    public string CategoryLabel { get; init; } = string.Empty;
    public string Target { get; init; } = string.Empty;
    public string? Arguments { get; init; }
    public string? IconPath { get; init; }
    public string? Glyph { get; init; }
    public IReadOnlyList<string> Keywords { get; init; } = Array.Empty<string>();
    public string ProviderId { get; init; } = string.Empty;
    public bool CanPin { get; init; } = true;
    public bool RequiresConfirmation { get; init; }
    public string? ConfirmationTitle { get; init; }
    public string? ConfirmationMessage { get; init; }
    public double BasePriority { get; init; }
    public double Score { get; set; }
    public IReadOnlyList<int> TitleMatchIndices { get; set; } = Array.Empty<int>();
    public bool IsFavorite { get; set; }
    public int UseCount { get; set; }
    public DateTimeOffset? LastUsedAt { get; set; }
    public Func<CancellationToken, Task<ExecutionResult>>? ExecuteAsync { get; init; }
    public IReadOnlyList<SearchAction> SecondaryActions { get; init; } = Array.Empty<SearchAction>();

    public SearchItem CloneForResult(double score, IReadOnlyList<int> matchIndices, bool isFavorite, int useCount, DateTimeOffset? lastUsedAt)
    {
        return new SearchItem
        {
            Id = Id,
            Title = Title,
            Subtitle = Subtitle,
            Category = Category,
            CategoryLabel = CategoryLabel,
            Target = Target,
            Arguments = Arguments,
            IconPath = IconPath,
            Glyph = Glyph,
            Keywords = Keywords,
            ProviderId = ProviderId,
            CanPin = CanPin,
            RequiresConfirmation = RequiresConfirmation,
            ConfirmationTitle = ConfirmationTitle,
            ConfirmationMessage = ConfirmationMessage,
            BasePriority = BasePriority,
            Score = score,
            TitleMatchIndices = matchIndices,
            IsFavorite = isFavorite,
            UseCount = useCount,
            LastUsedAt = lastUsedAt,
            ExecuteAsync = ExecuteAsync,
            SecondaryActions = SecondaryActions
        };
    }
}
