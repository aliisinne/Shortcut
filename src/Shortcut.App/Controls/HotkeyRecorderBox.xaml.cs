using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Shortcut.Core.Models;

namespace Shortcut.App.Controls;

public partial class HotkeyRecorderBox : System.Windows.Controls.UserControl
{
    public static readonly DependencyProperty HotkeyProperty = DependencyProperty.Register(
        nameof(Hotkey),
        typeof(HotkeyGesture),
        typeof(HotkeyRecorderBox),
        new FrameworkPropertyMetadata(HotkeyGesture.Default, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnHotkeyChanged));

    public event EventHandler<HotkeyGesture>? HotkeyRecorded;

    private bool _isRecording;

    public HotkeyGesture Hotkey
    {
        get => (HotkeyGesture)GetValue(HotkeyProperty);
        set => SetValue(HotkeyProperty, value);
    }

    public HotkeyRecorderBox()
    {
        InitializeComponent();
        PreviewKeyDown += OnPreviewKeyDown;
        LostKeyboardFocus += (_, _) => StopRecording();
        UpdateDisplay();
    }

    private static void OnHotkeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is HotkeyRecorderBox box)
        {
            box.UpdateDisplay();
        }
    }

    private void OnBorderClick(object sender, MouseButtonEventArgs e)
    {
        StartRecording();
        e.Handled = true;
    }

    private string Loc(string key, string fallback) =>
        TryFindResource(key) as string ?? fallback;

    private void StartRecording()
    {
        _isRecording = true;
        Focus();
        Keyboard.Focus(this);
        OuterBorder.SetResourceReference(Border.BorderBrushProperty, "AccentBrush");
        DisplayText.Text = Loc("Loc_Hotkey_PressKeys", "Press keys...");
        HintText.Text = Loc("Loc_Hotkey_EscCancel", "Esc to cancel");
    }

    private void StopRecording()
    {
        _isRecording = false;
        OuterBorder.SetResourceReference(Border.BorderBrushProperty, "ControlBorderBrush");
        UpdateDisplay();
    }

    public void UpdateDisplay()
    {
        DisplayText.Text = Hotkey?.FormatDisplay() ?? HotkeyGesture.Default.FormatDisplay();
        HintText.Text = Loc("Loc_Hotkey_ClickToChange", "Click to change");
    }

    private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (!_isRecording) return;
        e.Handled = true;

        Key key = e.Key == Key.System ? e.SystemKey : e.Key;

        if (key == Key.Escape)
        {
            StopRecording();
            return;
        }

        // Ignore standalone modifier presses
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt or
            Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return;
        }

        var mods = HotkeyModifiers.None;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) mods |= HotkeyModifiers.Control;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= HotkeyModifiers.Alt;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= HotkeyModifiers.Shift;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Windows)) mods |= HotkeyModifiers.Windows;

        if (mods == HotkeyModifiers.None)
        {
            HintText.Text = Loc("Loc_Hotkey_NeedModifier", "Include Ctrl/Alt/Shift/Win");
            return;
        }

        int vk = KeyInterop.VirtualKeyFromKey(key);
        if (vk <= 0) return;

        var gesture = new HotkeyGesture
        {
            Modifiers = mods,
            VirtualKey = vk,
            KeyDisplay = FormatKeyName(key)
        };

        Hotkey = gesture;
        StopRecording();
        HotkeyRecorded?.Invoke(this, gesture);
    }

    private static string FormatKeyName(Key key)
    {
        if (key >= Key.D0 && key <= Key.D9) return ((char)('0' + (key - Key.D0))).ToString();
        if (key == Key.Oem3) return "`";
        return key.ToString();
    }
}
