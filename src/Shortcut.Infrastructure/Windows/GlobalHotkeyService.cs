using System.Runtime.InteropServices;
using System.Windows.Interop;
using Shortcut.Core.Models;

namespace Shortcut.Infrastructure.Windows;

public sealed record HotkeyRegistrationResult(bool Success, string? ErrorMessage, HotkeyGesture? ActiveGesture);

public sealed class GlobalHotkeyService : IDisposable
{
    private const int HotkeyId = 0x5144; // 'QD'
    private HwndSource? _hwndSource;
    private bool _isRegistered;
    private HotkeyGesture? _activeGesture;

    public event EventHandler? HotkeyPressed;
    public HotkeyGesture? ActiveGesture => _activeGesture;
    public bool IsRegistered => _isRegistered;

    public void Initialize()
    {
        if (_hwndSource is not null) return;

        var parameters = new HwndSourceParameters("Shortcut_HotkeyHost")
        {
            Width = 0,
            Height = 0,
            PositionX = 0,
            PositionY = 0,
            WindowStyle = 0,
            ParentWindow = new IntPtr(-3) // HWND_MESSAGE (message-only window)
        };

        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);
    }

    public HotkeyRegistrationResult Register(HotkeyGesture gesture)
    {
        if (!gesture.IsValid)
        {
            return new HotkeyRegistrationResult(false, "Hotkey must include at least one modifier (Ctrl, Alt, Shift, or Win) and a key.", _activeGesture);
        }

        Initialize();
        UnregisterCurrent();

        uint mods = NativeMethods.MOD_NOREPEAT;
        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Alt)) mods |= NativeMethods.MOD_ALT;
        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Control)) mods |= NativeMethods.MOD_CONTROL;
        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Shift)) mods |= NativeMethods.MOD_SHIFT;
        if (gesture.Modifiers.HasFlag(HotkeyModifiers.Windows)) mods |= NativeMethods.MOD_WIN;

        bool ok = NativeMethods.RegisterHotKey(_hwndSource!.Handle, HotkeyId, mods, (uint)gesture.VirtualKey);
        if (!ok)
        {
            int err = Marshal.GetLastWin32Error();
            string reason = err == 1409
                ? $"'{gesture.FormatDisplay()}' is already in use by another application or Windows."
                : $"Could not register '{gesture.FormatDisplay()}' (Win32 error {err}).";
            return new HotkeyRegistrationResult(false, reason, _activeGesture);
        }

        _isRegistered = true;
        _activeGesture = new HotkeyGesture
        {
            Modifiers = gesture.Modifiers,
            VirtualKey = gesture.VirtualKey,
            KeyDisplay = gesture.KeyDisplay
        };
        return new HotkeyRegistrationResult(true, null, _activeGesture);
    }

    public HotkeyRegistrationResult RegisterWithFallback(HotkeyGesture preferred)
    {
        var primary = Register(preferred);
        if (primary.Success) return primary;

        // Try sensible non-conflicting fallback if Alt+Space is taken (e.g. by PowerToys Run)
        var fallbacks = new[]
        {
            new HotkeyGesture { Modifiers = HotkeyModifiers.Control | HotkeyModifiers.Alt, VirtualKey = 0x20, KeyDisplay = "Space" },
            new HotkeyGesture { Modifiers = HotkeyModifiers.Alt | HotkeyModifiers.Shift, VirtualKey = 0x20, KeyDisplay = "Space" }
        };

        foreach (var fb in fallbacks)
        {
            if (fb.Equals(preferred)) continue;
            var res = Register(fb);
            if (res.Success)
            {
                return new HotkeyRegistrationResult(
                    true,
                    $"{primary.ErrorMessage} Temporarily bound to {fb.FormatDisplay()} instead.",
                    res.ActiveGesture);
            }
        }

        return primary;
    }

    public void UnregisterCurrent()
    {
        if (_hwndSource is not null && _isRegistered)
        {
            NativeMethods.UnregisterHotKey(_hwndSource.Handle, HotkeyId);
            _isRegistered = false;
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
        {
            handled = true;
            HotkeyPressed?.Invoke(this, EventArgs.Empty);
        }
        return IntPtr.Zero;
    }

    public void Dispose()
    {
        UnregisterCurrent();
        if (_hwndSource is not null)
        {
            _hwndSource.RemoveHook(WndProc);
            _hwndSource.Dispose();
            _hwndSource = null;
        }
    }
}
