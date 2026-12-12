using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Shortcut.App.Localization;
using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;
using Shortcut.Core.Search;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.App.ViewModels;

public sealed partial class LauncherViewModel : ObservableObject
{
    private readonly SearchEngine _searchEngine;
    private readonly IUsageRepository _usageRepository;
    private readonly IFavoritesRepository _favoritesRepository;
    private readonly ISettingsService _settingsService;
    private readonly ShellIconExtractor _iconExtractor;
    private readonly LocalizationManager _loc;
    private CancellationTokenSource? _searchCts;

    public ObservableCollection<SearchResultViewModel> Results { get; } = new();

    [ObservableProperty]
    private string _queryText = string.Empty;

    [ObservableProperty]
    private SearchResultViewModel? _selectedResult;

    [ObservableProperty]
    private string? _activeScopeBadge;

    [ObservableProperty]
    private string _sectionHeaderText = "Favorites & Recent";

    [ObservableProperty]
    private bool _hasResults;

    [ObservableProperty]
    private bool _showEmptyPlaceholder;

    [ObservableProperty]
    private string _emptyStateMessage = "Type to search apps, files, folders, or commands";

    [ObservableProperty]
    private string? _statusMessage;

    [ObservableProperty]
    private bool _isStatusError;

    [ObservableProperty]
    private SearchResultViewModel? _pendingConfirmationItem;

    [ObservableProperty]
    private string _confirmationTitle = string.Empty;

    [ObservableProperty]
    private string _confirmationMessage = string.Empty;

    public bool HasPendingConfirmation => PendingConfirmationItem is not null;
    public bool HasStatusMessage => !string.IsNullOrWhiteSpace(StatusMessage);
    public bool HasScopeBadge => !string.IsNullOrWhiteSpace(ActiveScopeBadge);

    public event EventHandler? RequestCloseLauncher;
    public event EventHandler? RequestOpenSettings;
    public event EventHandler? RequestOpenClipboard;

    public LauncherViewModel(
        SearchEngine searchEngine,
        IUsageRepository usageRepository,
        IFavoritesRepository favoritesRepository,
        ISettingsService settingsService,
        ShellIconExtractor iconExtractor,
        LocalizationManager localizationManager)
    {
        _searchEngine = searchEngine;
        _usageRepository = usageRepository;
        _favoritesRepository = favoritesRepository;
        _settingsService = settingsService;
        _iconExtractor = iconExtractor;
        _loc = localizationManager;
        _loc.LanguageChanged += (_, _) => UpdateScopeMetadata(QueryText);
        UpdateScopeMetadata(string.Empty);
    }

    partial void OnQueryTextChanged(string value)
    {
        CancelPendingConfirmation();
        ClearStatus();
        UpdateScopeMetadata(value);
        _ = ExecuteSearchDebouncedAsync(value);
    }

    partial void OnPendingConfirmationItemChanged(SearchResultViewModel? value)
    {
        OnPropertyChanged(nameof(HasPendingConfirmation));
    }

    partial void OnStatusMessageChanged(string? value)
    {
        OnPropertyChanged(nameof(HasStatusMessage));
    }

    partial void OnActiveScopeBadgeChanged(string? value)
    {
        OnPropertyChanged(nameof(HasScopeBadge));
    }

    public async Task OnLauncherOpenedAsync()
    {
        CancelPendingConfirmation();
        ClearStatus();
        QueryText = string.Empty;
        UpdateScopeMetadata(string.Empty);
        await RunSearchCoreAsync(string.Empty, CancellationToken.None);
    }

    public void ShowTransientNotice(string message, bool isError = false)
    {
        StatusMessage = message;
        IsStatusError = isError;
    }

    public void MoveSelection(int delta)
    {
        if (Results.Count == 0) return;

        int currentIdx = SelectedResult is null ? -1 : Results.IndexOf(SelectedResult);
        int nextIdx;
        if (currentIdx < 0)
        {
            nextIdx = delta >= 0 ? 0 : Results.Count - 1;
        }
        else
        {
            nextIdx = (currentIdx + delta + Results.Count) % Results.Count;
        }

        SelectedResult = Results[nextIdx];
    }

    [RelayCommand]
    public async Task ExecuteSelectedAsync()
    {
        if (PendingConfirmationItem is not null)
        {
            await ConfirmPendingActionAsync();
            return;
        }

        var target = SelectedResult ?? Results.FirstOrDefault();
        if (target is null) return;

        await ExecuteItemAsync(target);
    }

    public async Task ExecuteItemAsync(SearchResultViewModel vm)
    {
        if (vm.RequiresConfirmation && _settingsService.Current.Privacy.ConfirmRiskyCommands)
        {
            PendingConfirmationItem = vm;
            ConfirmationTitle = vm.Item.ConfirmationTitle ?? $"Run {vm.Title}?";
            ConfirmationMessage = vm.Item.ConfirmationMessage ?? "This system action may affect open applications or unsaved work.";
            return;
        }

        await InvokeItemActionAsync(vm);
    }

    [RelayCommand]
    public async Task ConfirmPendingActionAsync()
    {
        var vm = PendingConfirmationItem;
        CancelPendingConfirmation();
        if (vm is null) return;

        await InvokeItemActionAsync(vm);
    }

    [RelayCommand]
    public void CancelPendingConfirmation()
    {
        PendingConfirmationItem = null;
        ConfirmationTitle = string.Empty;
        ConfirmationMessage = string.Empty;
    }

    [RelayCommand]
    public async Task ExecuteSecondaryActionAsync(SearchResultViewModel? item = null)
    {
        var target = item ?? SelectedResult;
        if (target is null || target.Item.SecondaryActions.Count == 0) return;

        var action = target.Item.SecondaryActions[0];
        var result = await action.ExecuteAsync(CancellationToken.None);
        HandleExecutionResult(result);
    }

    [RelayCommand]
    public async Task CopySelectedTargetAsync()
    {
        var target = SelectedResult;
        if (target is null) return;

        var copyAction = target.Item.SecondaryActions.FirstOrDefault(a => a.Id == "copy_path");
        if (copyAction is not null)
        {
            var res = await copyAction.ExecuteAsync(CancellationToken.None);
            HandleExecutionResult(res);
            return;
        }

        if (!string.IsNullOrWhiteSpace(target.Item.Target))
        {
            try
            {
                System.Windows.Clipboard.SetText(target.Item.Target);
                ShowTransientNotice(_loc.Get("Loc_Launcher_Notice_Copied", "Copied to clipboard."), isError: false);
            }
            catch { }
        }
    }

    [RelayCommand]
    public async Task ToggleFavoriteAsync(SearchResultViewModel? item = null)
    {
        var target = item ?? SelectedResult;
        if (target is null || !target.CanPin) return;

        if (target.IsFavorite)
        {
            await _favoritesRepository.RemoveAsync(target.Id);
            target.IsFavorite = false;
            ShowTransientNotice(_loc.Format("Loc_Launcher_Notice_Unpinned", target.Title));
        }
        else
        {
            await _favoritesRepository.AddOrUpdateAsync(new FavoriteEntry
            {
                ItemId = target.Id,
                Title = target.Title,
                Subtitle = target.Subtitle,
                Category = target.Item.Category,
                Target = target.Item.Target,
                Arguments = target.Item.Arguments,
                IconPath = target.Item.IconPath,
                Glyph = target.Item.Glyph,
                AddedAt = DateTimeOffset.UtcNow
            });
            target.IsFavorite = true;
            ShowTransientNotice(_loc.Format("Loc_Launcher_Notice_Pinned", target.Title));
        }

        if (string.IsNullOrWhiteSpace(QueryText))
        {
            await RunSearchCoreAsync(string.Empty, CancellationToken.None);
        }
    }

    [RelayCommand]
    private void OpenSettings()
    {
        RequestCloseLauncher?.Invoke(this, EventArgs.Empty);
        RequestOpenSettings?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void OpenClipboard()
    {
        RequestCloseLauncher?.Invoke(this, EventArgs.Empty);
        RequestOpenClipboard?.Invoke(this, EventArgs.Empty);
    }

    [RelayCommand]
    private void ApplyQuickFilter(string prefix)
    {
        QueryText = prefix;
    }

    private async Task InvokeItemActionAsync(SearchResultViewModel vm)
    {
        if (vm.Item.ExecuteAsync is null) return;

        try
        {
            var result = await vm.Item.ExecuteAsync(CancellationToken.None);
            if (result.Success && _settingsService.Current.Privacy.TrackRecentUsage &&
                vm.Item.Category is SearchCategory.Application or SearchCategory.File or SearchCategory.Folder or SearchCategory.Command)
            {
                await _usageRepository.RecordUsageAsync(vm.Id);
            }

            HandleExecutionResult(result);
        }
        catch (Exception ex)
        {
            ShowTransientNotice($"Action failed: {ex.Message}", isError: true);
        }
    }

    private void HandleExecutionResult(ExecutionResult result)
    {
        if (result.Success)
        {
            if (result.CloseLauncher)
            {
                RequestCloseLauncher?.Invoke(this, EventArgs.Empty);
            }
            else if (!string.IsNullOrWhiteSpace(result.Message))
            {
                ShowTransientNotice(result.Message, isError: false);
            }
        }
        else
        {
            ShowTransientNotice(result.Message ?? "Unable to complete action.", isError: true);
        }
    }

    private async Task ExecuteSearchDebouncedAsync(string query)
    {
        _searchCts?.Cancel();
        _searchCts?.Dispose();
        var cts = new CancellationTokenSource();
        _searchCts = cts;

        try
        {
            if (!string.IsNullOrWhiteSpace(query))
            {
                await Task.Delay(18, cts.Token);
            }
            await RunSearchCoreAsync(query, cts.Token);
        }
        catch (OperationCanceledException)
        {
            // Superseded by newer keystroke
        }
    }

    private async Task RunSearchCoreAsync(string query, CancellationToken ct)
    {
        var items = await _searchEngine.SearchAsync(query, ct);
        ct.ThrowIfCancellationRequested();

        var viewModels = items.Select(i => new SearchResultViewModel(i, _iconExtractor)).ToList();

        Results.Clear();
        foreach (var vm in viewModels)
        {
            Results.Add(vm);
        }

        HasResults = Results.Count > 0;
        ShowEmptyPlaceholder = !HasResults;
        SelectedResult = Results.FirstOrDefault();

        if (!HasResults)
        {
            EmptyStateMessage = string.IsNullOrWhiteSpace(query)
                ? _loc.Get("Loc_Launcher_EmptyInitial")
                : _loc.Format("Loc_Launcher_EmptyNoMatches", query.Trim());
        }
    }

    private void UpdateScopeMetadata(string rawQuery)
    {
        var parsed = QueryParser.Parse(rawQuery);
        ActiveScopeBadge = parsed.Scope switch
        {
            SearchScope.Commands => _loc.Get("Loc_Launcher_Scope_Commands"),
            SearchScope.Clipboard => _loc.Get("Loc_Launcher_Scope_Clipboard"),
            SearchScope.Files => _loc.Get("Loc_Launcher_Scope_Files"),
            SearchScope.Favorites => _loc.Get("Loc_Launcher_Scope_Favorites"),
            SearchScope.Applications => _loc.Get("Loc_Launcher_Scope_Apps"),
            SearchScope.Calculator => _loc.Get("Loc_Launcher_Scope_Calculator"),
            _ => null
        };

        SectionHeaderText = parsed.IsEmpty
            ? _loc.Get("Loc_Launcher_Header_FavRecent")
            : parsed.Scope switch
            {
                SearchScope.Commands => _loc.Get("Loc_Launcher_Header_Commands"),
                SearchScope.Clipboard => _loc.Get("Loc_Launcher_Header_Clipboard"),
                SearchScope.Files => _loc.Get("Loc_Launcher_Header_Files"),
                SearchScope.Favorites => _loc.Get("Loc_Launcher_Header_Favorites"),
                SearchScope.Calculator => _loc.Get("Loc_Launcher_Header_Calculator"),
                _ => _loc.Get("Loc_Launcher_Header_BestMatches")
            };
    }

    private void ClearStatus()
    {
        StatusMessage = null;
        IsStatusError = false;
    }
}
