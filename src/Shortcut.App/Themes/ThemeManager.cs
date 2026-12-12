using System.Windows;
using Microsoft.Win32;
using Shortcut.Core.Models;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.App.Themes;

public sealed class ThemeManager : IDisposable
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
    private AppThemeMode _currentMode = AppThemeMode.System;
    private bool _isCurrentlyDark;

    public bool IsDarkTheme => _isCurrentlyDark;
    public AppThemeMode CurrentMode => _currentMode;
    public event EventHandler<bool>? ThemeChanged;

    public ThemeManager()
    {
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;
    }

    public void ApplyTheme(AppThemeMode mode)
    {
        _currentMode = mode;
        bool useDark = mode switch
        {
            AppThemeMode.Dark => true,
            AppThemeMode.Light => false,
            _ => IsWindowsDarkModeEnabled()
        };

        _isCurrentlyDark = useDark;

        var app = System.Windows.Application.Current;
        if (app is null) return;

        app.Dispatcher.Invoke(() =>
        {
            var dicts = app.Resources.MergedDictionaries;
            var existingTheme = dicts.FirstOrDefault(d =>
                d.Source is not null &&
                (d.Source.OriginalString.EndsWith("LightTheme.xaml", StringComparison.OrdinalIgnoreCase) ||
                 d.Source.OriginalString.EndsWith("DarkTheme.xaml", StringComparison.OrdinalIgnoreCase)));

            var newUri = new Uri(useDark ? "Themes/DarkTheme.xaml" : "Themes/LightTheme.xaml", UriKind.Relative);
            var newDict = new ResourceDictionary { Source = newUri };

            if (existingTheme is not null)
            {
                int idx = dicts.IndexOf(existingTheme);
                dicts[idx] = newDict;
            }
            else
            {
                dicts.Insert(0, newDict);
            }

            // Re-apply DWM attributes on all active windows
            foreach (Window win in app.Windows)
            {
                var style = win.Tag is WindowBackdropStyle s ? s : WindowBackdropStyle.Mica;
                WindowInteropHelperEx.ApplyWindowChromeAttributes(win, useDark, style);
            }
        });

        ThemeChanged?.Invoke(this, useDark);
    }

    public static bool IsWindowsDarkModeEnabled()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            object? val = key?.GetValue("AppsUseLightTheme");
            if (val is int intVal)
            {
                return intVal == 0;
            }
        }
        catch { }

        return false;
    }

    private void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category == UserPreferenceCategory.General && _currentMode == AppThemeMode.System)
        {
            bool nowDark = IsWindowsDarkModeEnabled();
            if (nowDark != _isCurrentlyDark)
            {
                ApplyTheme(AppThemeMode.System);
            }
        }
    }

    public void Dispose()
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
    }
}
