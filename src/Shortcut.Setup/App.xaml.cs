using System.Windows;
using System.Windows.Media;
using Shortcut.Setup.Services;
using Shortcut.Setup.Views;
using Color = System.Windows.Media.Color;

namespace Shortcut.Setup;

public partial class App : System.Windows.Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        bool isUninstall = e.Args.Any(a => a.Equals("--uninstall", StringComparison.OrdinalIgnoreCase));
        bool isQuiet = e.Args.Any(a => a.Equals("--quiet", StringComparison.OrdinalIgnoreCase));
        bool isSmoke = e.Args.Any(a => a.Equals("--smoke-test", StringComparison.OrdinalIgnoreCase));
        int capIdx = Array.FindIndex(e.Args, a => a.Equals("--capture-screenshot", StringComparison.OrdinalIgnoreCase));
        string? screenshotOut = capIdx >= 0 && capIdx + 1 < e.Args.Length ? e.Args[capIdx + 1] : null;

        if (isUninstall && isQuiet)
        {
            var engine = new InstallerEngine();
            await engine.UninstallAsync(null, removeUserData: false);
            Shutdown(0);
            return;
        }

        bool isDark = SetupDwmHelper.IsWindowsDarkMode();
        ApplyThemeResources(isDark);

        var win = new SetupWindow(isUninstall, isDark);
        MainWindow = win;
        win.Show();

        if (!string.IsNullOrWhiteSpace(screenshotOut))
        {
            await win.CapturePreviewScreenshotsAsync(screenshotOut);
            Shutdown(0);
            return;
        }

        if (isSmoke)
        {
            await Task.Delay(900);
            Shutdown(0);
        }
    }

    public static void ApplyThemeResources(bool isDark)
    {
        var res = Current.Resources;
        if (isDark)
        {
            res["AppBgBrush"] = new SolidColorBrush(Color.FromRgb(0x20, 0x20, 0x20));
            res["RailBgBrush"] = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A));
            res["CardBgBrush"] = new SolidColorBrush(Color.FromRgb(0x2B, 0x2B, 0x2B));
            res["CardBorderBrush"] = new SolidColorBrush(Color.FromArgb(0x18, 0xFF, 0xFF, 0xFF));
            res["DividerBrush"] = new SolidColorBrush(Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF));
            res["ControlFillBrush"] = new SolidColorBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF));
            res["ControlHoverBrush"] = new SolidColorBrush(Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF));
            res["ControlBorderBrush"] = new SolidColorBrush(Color.FromArgb(0x20, 0xFF, 0xFF, 0xFF));
            res["TextPrimaryBrush"] = new SolidColorBrush(Colors.White);
            res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(0xC2, 0xC2, 0xC2));
            res["TextTertiaryBrush"] = new SolidColorBrush(Color.FromRgb(0x8E, 0x8E, 0x8E));
            res["AccentBrush"] = new SolidColorBrush(Color.FromRgb(0x60, 0xCD, 0xFF));
            res["AccentHoverBrush"] = new SolidColorBrush(Color.FromRgb(0x78, 0xD6, 0xFF));
            res["AccentSubtleBrush"] = new SolidColorBrush(Color.FromArgb(0x1E, 0x60, 0xCD, 0xFF));
            res["TextOnAccentBrush"] = new SolidColorBrush(Colors.Black);
            res["DangerBrush"] = new SolidColorBrush(Color.FromRgb(0xFF, 0x99, 0xA4));
            res["SuccessBrush"] = new SolidColorBrush(Color.FromRgb(0x6C, 0xCB, 0x5F));
        }
        else
        {
            res["AppBgBrush"] = new SolidColorBrush(Color.FromRgb(0xF3, 0xF3, 0xF3));
            res["RailBgBrush"] = new SolidColorBrush(Color.FromRgb(0xEA, 0xEA, 0xEA));
            res["CardBgBrush"] = new SolidColorBrush(Colors.White);
            res["CardBorderBrush"] = new SolidColorBrush(Color.FromArgb(0x14, 0x00, 0x00, 0x00));
            res["DividerBrush"] = new SolidColorBrush(Color.FromArgb(0x12, 0x00, 0x00, 0x00));
            res["ControlFillBrush"] = new SolidColorBrush(Color.FromArgb(0xB3, 0xFF, 0xFF, 0xFF));
            res["ControlHoverBrush"] = new SolidColorBrush(Color.FromRgb(0xF6, 0xF6, 0xF6));
            res["ControlBorderBrush"] = new SolidColorBrush(Color.FromArgb(0x22, 0x00, 0x00, 0x00));
            res["TextPrimaryBrush"] = new SolidColorBrush(Color.FromRgb(0x1A, 0x1A, 0x1A));
            res["TextSecondaryBrush"] = new SolidColorBrush(Color.FromRgb(0x5A, 0x5A, 0x5A));
            res["TextTertiaryBrush"] = new SolidColorBrush(Color.FromRgb(0x76, 0x76, 0x76));
            res["AccentBrush"] = new SolidColorBrush(Color.FromRgb(0x00, 0x5F, 0xB8));
            res["AccentHoverBrush"] = new SolidColorBrush(Color.FromRgb(0x00, 0x52, 0x9F));
            res["AccentSubtleBrush"] = new SolidColorBrush(Color.FromArgb(0x14, 0x00, 0x5F, 0xB8));
            res["TextOnAccentBrush"] = new SolidColorBrush(Colors.White);
            res["DangerBrush"] = new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C));
            res["SuccessBrush"] = new SolidColorBrush(Color.FromRgb(0x0F, 0x7B, 0x0F));
        }
    }
}
