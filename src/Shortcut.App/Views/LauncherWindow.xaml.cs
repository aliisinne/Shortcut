using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using Shortcut.App.Themes;
using Shortcut.App.ViewModels;
using Shortcut.Core.Abstractions;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.App.Views;

public partial class LauncherWindow : Window
{
    private readonly LauncherViewModel _viewModel;
    private readonly ThemeManager _themeManager;
    private readonly ISettingsService _settingsService;
    private bool _isShowing;

    public LauncherWindow(
        LauncherViewModel viewModel,
        ThemeManager themeManager,
        ISettingsService settingsService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _themeManager = themeManager;
        _settingsService = settingsService;
        Tag = WindowBackdropStyle.Acrylic;
        DataContext = _viewModel;

        _viewModel.RequestCloseLauncher += (_, _) => HideLauncher();
        SourceInitialized += OnSourceInitialized;
    }

    private void OnSourceInitialized(object? sender, EventArgs e)
    {
        WindowInteropHelperEx.ApplyWindowChromeAttributes(this, _themeManager.IsDarkTheme, WindowBackdropStyle.Acrylic, roundedCorners: true);
    }

    public async void ShowAndFocus()
    {
        _isShowing = true;
        try
        {
            await _viewModel.OnLauncherOpenedAsync();

            WindowInteropHelperEx.PositionLauncherOnActiveMonitor(this, _settingsService.Current.OpenOnActiveMonitor);

            Opacity = 0;
            Show();
            WindowInteropHelperEx.ApplyWindowChromeAttributes(this, _themeManager.IsDarkTheme, WindowBackdropStyle.Acrylic, roundedCorners: true);
            WindowInteropHelperEx.ForceForegroundFocus(this);

            SearchBox.Focus();
            Keyboard.Focus(SearchBox);
            SearchBox.SelectAll();

            // Subtle, crisp 90ms Windows 11 reveal fade
            var anim = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(90))
            {
                EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
            };
            BeginAnimation(OpacityProperty, anim);
        }
        finally
        {
            _isShowing = false;
        }
    }

    public void HideLauncher()
    {
        if (!IsVisible) return;
        _viewModel.CancelPendingConfirmation();
        Hide();
    }

    public void ToggleLauncher()
    {
        if (IsVisible)
        {
            HideLauncher();
        }
        else
        {
            ShowAndFocus();
        }
    }

    private void OnWindowDeactivated(object? sender, EventArgs e)
    {
        if (_isShowing) return;
        if (_settingsService.Current.HideOnDeactivate && IsVisible)
        {
            HideLauncher();
        }
    }

    private async void OnWindowPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key == Key.Escape)
        {
            e.Handled = true;
            if (_viewModel.HasPendingConfirmation)
            {
                _viewModel.CancelPendingConfirmation();
                return;
            }
            if (!string.IsNullOrEmpty(_viewModel.QueryText))
            {
                _viewModel.QueryText = string.Empty;
                return;
            }
            HideLauncher();
            return;
        }

        if (key == Key.Down)
        {
            e.Handled = true;
            _viewModel.MoveSelection(1);
            return;
        }

        if (key == Key.Up)
        {
            e.Handled = true;
            _viewModel.MoveSelection(-1);
            return;
        }

        if (key == Key.PageDown)
        {
            e.Handled = true;
            _viewModel.MoveSelection(5);
            return;
        }

        if (key == Key.PageUp)
        {
            e.Handled = true;
            _viewModel.MoveSelection(-5);
            return;
        }

        if (key == Key.Enter)
        {
            e.Handled = true;
            if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
            {
                await _viewModel.ExecuteSecondaryActionAsync();
            }
            else
            {
                await _viewModel.ExecuteSelectedAsync();
            }
            return;
        }

        if (key == Key.P && Keyboard.Modifiers == ModifierKeys.Alt)
        {
            e.Handled = true;
            await _viewModel.ToggleFavoriteAsync();
            return;
        }

        if (key == Key.C && Keyboard.Modifiers == ModifierKeys.Control && string.IsNullOrEmpty(SearchBox.SelectedText))
        {
            e.Handled = true;
            await _viewModel.CopySelectedTargetAsync();
            return;
        }

        if (key == Key.OemComma && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            _viewModel.OpenSettingsCommand.Execute(null);
            return;
        }

        if (key == Key.V && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift))
        {
            e.Handled = true;
            _viewModel.OpenClipboardCommand.Execute(null);
        }
    }

    private void OnResultsSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (ResultsList.SelectedItem is not null)
        {
            ResultsList.ScrollIntoView(ResultsList.SelectedItem);
        }
    }

    private async void OnResultsDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (ResultsList.SelectedItem is SearchResultViewModel vm)
        {
            await _viewModel.ExecuteItemAsync(vm);
        }
    }

    private async void OnPinButtonClick(object sender, RoutedEventArgs e)
    {
        e.Handled = true;
        if (sender is FrameworkElement fe && fe.DataContext is SearchResultViewModel vm)
        {
            await _viewModel.ToggleFavoriteAsync(vm);
            SearchBox.Focus();
        }
    }

    private void OnQuickFilterClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement fe && fe.Tag is string prefix)
        {
            _viewModel.QueryText = prefix;
            SearchBox.Focus();
            SearchBox.CaretIndex = SearchBox.Text.Length;
        }
    }

    private async void OnContextOpenClick(object sender, RoutedEventArgs e)
    {
        await _viewModel.ExecuteSelectedAsync();
    }

    private async void OnContextSecondaryClick(object sender, RoutedEventArgs e)
    {
        await _viewModel.ExecuteSecondaryActionAsync();
    }

    private async void OnContextPinClick(object sender, RoutedEventArgs e)
    {
        await _viewModel.ToggleFavoriteAsync();
    }

    private async void OnContextCopyClick(object sender, RoutedEventArgs e)
    {
        await _viewModel.CopySelectedTargetAsync();
    }
}
