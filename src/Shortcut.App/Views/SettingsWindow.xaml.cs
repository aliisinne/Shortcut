using System.Windows;
using System.Windows.Controls;
using Shortcut.App.Localization;
using Shortcut.App.Themes;
using Shortcut.App.ViewModels;
using Shortcut.Core.Models;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.App.Views;

public partial class SettingsWindow : Window
{
    private readonly SettingsViewModel _viewModel;
    private readonly ThemeManager _themeManager;
    private readonly LocalizationManager _loc;

    public SettingsWindow(SettingsViewModel viewModel, ThemeManager themeManager, LocalizationManager localizationManager)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _themeManager = themeManager;
        _loc = localizationManager;
        Tag = WindowBackdropStyle.Mica;
        DataContext = _viewModel;

        _loc.LanguageChanged += (_, _) => Dispatcher.Invoke(() => HotkeyBox.UpdateDisplay());
        SourceInitialized += (_, _) =>
            WindowInteropHelperEx.ApplyWindowChromeAttributes(this, _themeManager.IsDarkTheme, WindowBackdropStyle.Mica);
    }

    public async void ShowAndLoad(int sectionIndex = 0)
    {
        await _viewModel.LoadAsync();
        _viewModel.SelectedSectionIndex = sectionIndex;
        UpdateVisibleSection(sectionIndex);
        Show();
        Activate();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }

    private void OnNavSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded) return;
        UpdateVisibleSection(NavList.SelectedIndex);
    }

    private void UpdateVisibleSection(int index)
    {
        if (PanelGeneral is null) return;
        PanelGeneral.Visibility = index == 0 ? Visibility.Visible : Visibility.Collapsed;
        PanelSearch.Visibility = index == 1 ? Visibility.Visible : Visibility.Collapsed;
        PanelFavorites.Visibility = index == 2 ? Visibility.Visible : Visibility.Collapsed;
        PanelClipboard.Visibility = index == 3 ? Visibility.Visible : Visibility.Collapsed;
        PanelPlugins.Visibility = index == 4 ? Visibility.Visible : Visibility.Collapsed;
        PanelAbout.Visibility = index == 5 ? Visibility.Visible : Visibility.Collapsed;
    }

    private async void OnHotkeyRecorded(object? sender, HotkeyGesture e)
    {
        await _viewModel.ApplyHotkeyAsync(e);
    }

    private async void OnRemoveFolderClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is string folder)
        {
            await _viewModel.RemoveIndexedFolderCommand.ExecuteAsync(folder);
        }
    }

    private async void OnRemoveExcludedAppClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is string app)
        {
            await _viewModel.RemoveExcludedAppCommand.ExecuteAsync(app);
        }
    }

    private async void OnMoveFavoriteUpClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is FavoriteEntry fav)
        {
            await _viewModel.MoveFavoriteUpCommand.ExecuteAsync(fav);
        }
    }

    private async void OnMoveFavoriteDownClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is FavoriteEntry fav)
        {
            await _viewModel.MoveFavoriteDownCommand.ExecuteAsync(fav);
        }
    }

    private async void OnLaunchFavoriteClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is FavoriteEntry fav)
        {
            await _viewModel.LaunchFavoriteCommand.ExecuteAsync(fav);
        }
    }

    private async void OnRemoveFavoriteClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is FavoriteEntry fav)
        {
            await _viewModel.RemoveFavoriteCommand.ExecuteAsync(fav);
        }
    }

    private async void OnPluginToggleClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.DataContext is PluginItemViewModel vm)
        {
            await _viewModel.TogglePluginCommand.ExecuteAsync(vm);
        }
    }

    private async void OnClearAllClipboardClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ConfirmationDialog(
            _loc.Get("Loc_Dialog_ClearAllClip_Title"),
            _loc.Get("Loc_Dialog_ClearAllClip_Msg"),
            confirmText: _loc.Get("Loc_Dialog_ClearAllClip_Btn"),
            isDanger: true,
            _themeManager)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            await _viewModel.ClearClipboardHistoryCommand.ExecuteAsync(null);
        }
    }

    private async void OnClearRecentClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ConfirmationDialog(
            _loc.Get("Loc_Dialog_ClearRecent_Title"),
            _loc.Get("Loc_Dialog_ClearRecent_Msg"),
            confirmText: _loc.Get("Loc_Dialog_ClearRecent_Btn"),
            isDanger: true,
            _themeManager)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            await _viewModel.ClearRecentHistoryCommand.ExecuteAsync(null);
        }
    }

    private async void OnResetDefaultsClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ConfirmationDialog(
            _loc.Get("Loc_Dialog_Reset_Title"),
            _loc.Get("Loc_Dialog_Reset_Msg"),
            confirmText: _loc.Get("Loc_Dialog_Reset_Btn"),
            isDanger: true,
            _themeManager)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            await _viewModel.ResetDefaultsCommand.ExecuteAsync(null);
        }
    }
}
