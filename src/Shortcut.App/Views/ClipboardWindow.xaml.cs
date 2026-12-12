using System.Windows;
using System.Windows.Input;
using Shortcut.App.Localization;
using Shortcut.App.Themes;
using Shortcut.App.ViewModels;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.App.Views;

public partial class ClipboardWindow : Window
{
    private readonly ClipboardViewModel _viewModel;
    private readonly ThemeManager _themeManager;
    private readonly LocalizationManager _loc;

    public ClipboardWindow(ClipboardViewModel viewModel, ThemeManager themeManager, LocalizationManager localizationManager)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _themeManager = themeManager;
        _loc = localizationManager;
        Tag = WindowBackdropStyle.Mica;
        DataContext = _viewModel;

        _viewModel.RequestClose += (_, _) => Hide();
        SourceInitialized += (_, _) =>
            WindowInteropHelperEx.ApplyWindowChromeAttributes(this, _themeManager.IsDarkTheme, WindowBackdropStyle.Mica);
    }

    public async void ShowAndLoad()
    {
        await _viewModel.LoadAsync();
        Show();
        Activate();
        FilterBox.Focus();
    }

    protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
    {
        e.Cancel = true;
        Hide();
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _viewModel.SelectedEntry is not null)
        {
            _viewModel.CopyEntry();
            e.Handled = true;
        }
    }

    private void OnClipDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (_viewModel.SelectedEntry is not null)
        {
            _viewModel.CopyEntry();
        }
    }

    private async void OnPinClipClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement fe && fe.DataContext is ClipboardEntryViewModel vm)
        {
            await _viewModel.TogglePinAsync(vm);
        }
    }

    private async void OnDeleteClipClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement fe && fe.DataContext is ClipboardEntryViewModel vm)
        {
            await _viewModel.DeleteEntryAsync(vm);
        }
    }

    private async void OnClearHistoryClick(object sender, RoutedEventArgs e)
    {
        var dialog = new ConfirmationDialog(
            _loc.Get("Loc_Dialog_ClearUnpinned_Title"),
            _loc.Get("Loc_Dialog_ClearUnpinned_Msg"),
            confirmText: _loc.Get("Loc_Dialog_ClearUnpinned_Btn"),
            isDanger: true,
            _themeManager)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            await _viewModel.ClearUnpinnedAsync();
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Hide();
}
