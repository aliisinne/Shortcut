using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Shortcut.Infrastructure.Windows;

public enum WindowBackdropStyle
{
    None,
    Mica,
    Acrylic
}

public static class WindowInteropHelperEx
{
    public static bool IsWindows11OrGreater => Environment.OSVersion.Version.Build >= 22000;
    public static bool SupportsSystemBackdrop => Environment.OSVersion.Version.Build >= 22621;

    public static void ApplyWindowChromeAttributes(Window window, bool isDark, WindowBackdropStyle backdropStyle, bool roundedCorners = true)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;

        // Immersive dark mode titlebar & frame
        int darkValue = isDark ? 1 : 0;
        NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkValue, sizeof(int));

        // Windows 11 native rounded corners
        if (IsWindows11OrGreater)
        {
            int cornerPref = roundedCorners ? NativeMethods.DWMWCP_ROUND : NativeMethods.DWMWCP_DEFAULT;
            NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref cornerPref, sizeof(int));

            // Subtle native 1px window border matching Windows 11 Fluent surface stroke
            int borderColor = isDark ? 0x00404040 : 0x00DCDCDC; // BGR COLORREF
            NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_BORDER_COLOR, ref borderColor, sizeof(int));
        }

        // Windows 11 22H2+ native Mica / Transient Acrylic backdrop
        if (SupportsSystemBackdrop && backdropStyle != WindowBackdropStyle.None)
        {
            var hwndSource = HwndSource.FromHwnd(handle);
            if (hwndSource?.CompositionTarget is not null)
            {
                hwndSource.CompositionTarget.BackgroundColor = Colors.Transparent;
            }

            int backdrop = backdropStyle == WindowBackdropStyle.Acrylic
                ? NativeMethods.DWMSBT_TRANSIENTWINDOW
                : NativeMethods.DWMSBT_MAINWINDOW;

            NativeMethods.DwmSetWindowAttribute(handle, NativeMethods.DWMWA_SYSTEMBACKDROP_TYPE, ref backdrop, sizeof(int));
        }
    }

    public static void PositionLauncherOnActiveMonitor(Window window, bool useActiveMonitor)
    {
        System.Windows.Forms.Screen targetScreen;
        if (useActiveMonitor && NativeMethods.GetCursorPos(out var pt))
        {
            targetScreen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(pt.X, pt.Y));
        }
        else
        {
            targetScreen = System.Windows.Forms.Screen.PrimaryScreen
                ?? System.Windows.Forms.Screen.AllScreens.First();
        }

        var dpi = VisualTreeHelper.GetDpi(window);
        double scaleX = dpi.DpiScaleX > 0 ? dpi.DpiScaleX : 1.0;
        double scaleY = dpi.DpiScaleY > 0 ? dpi.DpiScaleY : 1.0;

        var area = targetScreen.WorkingArea;
        double workLeft = area.Left / scaleX;
        double workTop = area.Top / scaleY;
        double workWidth = area.Width / scaleX;
        double workHeight = area.Height / scaleY;

        double winWidth = window.Width > 0 ? window.Width : 680;
        double left = workLeft + (workWidth - winWidth) / 2.0;
        // Upper-fifth placement (native Windows Search / PowerToys Run ergonomics)
        double top = workTop + Math.Max(48, Math.Min(workHeight * 0.17, 170));

        window.Left = Math.Round(left);
        window.Top = Math.Round(top);
    }

    public static void ForceForegroundFocus(Window window)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero) return;

        IntPtr foreground = NativeMethods.GetForegroundWindow();
        uint currentThread = NativeMethods.GetCurrentThreadId();
        uint foregroundThread = foreground != IntPtr.Zero
            ? NativeMethods.GetWindowThreadProcessId(foreground, out _)
            : 0;

        bool attached = false;
        try
        {
            if (foregroundThread != 0 && foregroundThread != currentThread)
            {
                attached = NativeMethods.AttachThreadInput(currentThread, foregroundThread, true);
            }

            NativeMethods.BringWindowToTop(handle);
            NativeMethods.SetForegroundWindow(handle);
            window.Activate();
            window.Focus();
        }
        finally
        {
            if (attached)
            {
                NativeMethods.AttachThreadInput(currentThread, foregroundThread, false);
            }
        }
    }
}
