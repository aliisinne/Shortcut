using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using Shortcut.Core.Models;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.App.ViewModels;

public sealed partial class SearchResultViewModel : ObservableObject
{
    public SearchItem Item { get; }

    [ObservableProperty]
    private bool _isFavorite;

    [ObservableProperty]
    private ImageSource? _icon;

    public string Id => Item.Id;
    public string Title => Item.Title;
    public string Subtitle => Item.Subtitle;
    public string CategoryLabel => Item.CategoryLabel;
    public string Glyph => Item.Glyph ?? "\uE721";
    public bool CanPin => Item.CanPin;
    public bool RequiresConfirmation => Item.RequiresConfirmation;
    public IReadOnlyList<int> TitleMatchIndices => Item.TitleMatchIndices;
    public bool HasImageIcon => Icon is not null;

    public string PrimaryHintKey => Item.Category switch
    {
        SearchCategory.Clipboard => "Loc_Launcher_Hint_Copy",
        SearchCategory.Calculator => "Loc_Launcher_Hint_Copy",
        SearchCategory.Command => Item.RequiresConfirmation ? "Loc_Launcher_Hint_Confirm" : "Loc_Launcher_Hint_Run",
        SearchCategory.Folder => "Loc_Launcher_Hint_OpenFolder",
        SearchCategory.Web => "Loc_Launcher_Hint_OpenUrl",
        _ => "Loc_Launcher_Hint_Open"
    };

    public string PrimaryHint =>
        System.Windows.Application.Current?.TryFindResource(PrimaryHintKey) as string ?? "Open";

    public string? SecondaryHint => Item.SecondaryActions.Count > 0
        ? $"{Item.SecondaryActions[0].ShortcutHint}: {Item.SecondaryActions[0].Label}"
        : null;

    public SearchResultViewModel(SearchItem item, ShellIconExtractor iconExtractor)
    {
        Item = item;
        _isFavorite = item.IsFavorite;

        if (!string.IsNullOrWhiteSpace(item.IconPath))
        {
            bool isDir = item.Category == SearchCategory.Folder;
            _icon = iconExtractor.GetIconForPath(item.IconPath, isDir);
        }
    }

    partial void OnIconChanged(ImageSource? value) => OnPropertyChanged(nameof(HasImageIcon));
}
