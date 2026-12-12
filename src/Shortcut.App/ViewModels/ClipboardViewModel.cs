using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shortcut.App.Localization;
using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;
using Shortcut.Infrastructure.Providers;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.App.ViewModels;

public sealed partial class ClipboardEntryViewModel : ObservableObject
{
    public ClipboardEntry Entry { get; }

    [ObservableProperty]
    private bool _isPinned;

    public long Id => Entry.Id;
    public string Preview => Entry.Preview;
    public string FullContent => Entry.Content;
    public string SourceApp => string.IsNullOrWhiteSpace(Entry.SourceApp) ? "System" : Entry.SourceApp;
    public string RelativeTime => ClipboardSearchProvider.FormatRelativeTime(Entry.CapturedAt);
    public string MetaLine => $"{SourceApp} • {RelativeTime} • {Entry.CharCount} chars";

    public ClipboardEntryViewModel(ClipboardEntry entry)
    {
        Entry = entry;
        _isPinned = entry.IsPinned;
    }
}

public sealed partial class ClipboardViewModel : ObservableObject
{
    private readonly IClipboardRepository _repository;
    private readonly ClipboardMonitorService _monitor;
    private readonly ISettingsService _settingsService;
    private readonly LocalizationManager _loc;

    public ObservableCollection<ClipboardEntryViewModel> Entries { get; } = new();

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private ClipboardEntryViewModel? _selectedEntry;

    [ObservableProperty]
    private bool _isPaused;

    [ObservableProperty]
    private string _statusText = string.Empty;

    public bool HasEntries => Entries.Count > 0;
    public bool IsEmpty => Entries.Count == 0;

    public event EventHandler? RequestClose;

    public ClipboardViewModel(
        IClipboardRepository repository,
        ClipboardMonitorService monitor,
        ISettingsService settingsService,
        LocalizationManager localizationManager)
    {
        _repository = repository;
        _monitor = monitor;
        _settingsService = settingsService;
        _loc = localizationManager;
        _isPaused = _settingsService.Current.Clipboard.IsPaused;
    }

    partial void OnSearchQueryChanged(string value)
    {
        _ = LoadAsync();
    }

    public async Task LoadAsync()
    {
        IsPaused = _settingsService.Current.Clipboard.IsPaused;
        var items = string.IsNullOrWhiteSpace(SearchQuery)
            ? await _repository.GetRecentAsync(150)
            : await _repository.SearchAsync(SearchQuery.Trim(), 100);

        Entries.Clear();
        foreach (var item in items)
        {
            Entries.Add(new ClipboardEntryViewModel(item));
        }

        SelectedEntry = Entries.FirstOrDefault();
        OnPropertyChanged(nameof(HasEntries));
        OnPropertyChanged(nameof(IsEmpty));
        StatusText = _loc.Format("Loc_Clipboard_SavedCount", Entries.Count);
    }

    [RelayCommand]
    public void CopyEntry(ClipboardEntryViewModel? entry = null)
    {
        var target = entry ?? SelectedEntry;
        if (target is null) return;

        _monitor.SetClipboardTextSafe(target.FullContent);
        StatusText = "Copied back to clipboard";
        RequestClose?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    public async Task TogglePinAsync(ClipboardEntryViewModel? entry = null)
    {
        var target = entry ?? SelectedEntry;
        if (target is null) return;

        bool next = !target.IsPinned;
        await _repository.SetPinnedAsync(target.Id, next);
        await LoadAsync();
    }

    [RelayCommand]
    public async Task DeleteEntryAsync(ClipboardEntryViewModel? entry = null)
    {
        var target = entry ?? SelectedEntry;
        if (target is null) return;

        await _repository.DeleteAsync(target.Id);
        await LoadAsync();
    }

    [RelayCommand]
    public async Task ClearUnpinnedAsync()
    {
        await _repository.ClearAsync(keepPinned: true);
        await LoadAsync();
        StatusText = "Cleared unpinned history";
    }

    [RelayCommand]
    public async Task ClearAllAsync()
    {
        await _repository.ClearAsync(keepPinned: false);
        await LoadAsync();
        StatusText = "Cleared all clipboard history";
    }

    [RelayCommand]
    public async Task TogglePauseAsync()
    {
        var settings = _settingsService.Current;
        settings.Clipboard.IsPaused = !settings.Clipboard.IsPaused;
        IsPaused = settings.Clipboard.IsPaused;
        await _settingsService.SaveAsync(settings);
        StatusText = IsPaused ? "Clipboard capture paused" : "Clipboard capture active";
    }
}
