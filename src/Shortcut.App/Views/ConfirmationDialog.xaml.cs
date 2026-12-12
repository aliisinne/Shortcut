using System.Windows;
using Shortcut.App.Themes;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.App.Views;

public partial class ConfirmationDialog : Window
{
    public ConfirmationDialog(
        string title,
        string message,
        string confirmText,
        bool isDanger,
        ThemeManager themeManager)
    {
        InitializeComponent();
        Title = title;
        TitleText.Text = title;
        MessageText.Text = message;
        ConfirmButton.Content = confirmText;
        ConfirmButton.Style = (Style)FindResource(isDanger ? "FluentDangerButtonStyle" : "FluentAccentButtonStyle");
        Tag = WindowBackdropStyle.None;

        SourceInitialized += (_, _) =>
            WindowInteropHelperEx.ApplyWindowChromeAttributes(this, themeManager.IsDarkTheme, WindowBackdropStyle.None);
    }

    private void OnConfirmClick(object sender, RoutedEventArgs e)
    {
        DialogResult = true;
        Close();
    }
}
