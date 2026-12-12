using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Shortcut.App.Localization;

namespace Shortcut.App.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly LocalizationManager _loc;
    private NotifyIcon? _notifyIcon;
    private ToolStripMenuItem? _openItem;
    private ToolStripMenuItem? _clipboardItem;
    private ToolStripMenuItem? _settingsItem;
    private ToolStripMenuItem? _pauseClipboardItem;
    private ToolStripMenuItem? _rebuildItem;
    private ToolStripMenuItem? _exitItem;
    private bool _isClipboardPaused;

    public event EventHandler? OpenLauncherRequested;
    public event EventHandler? OpenClipboardRequested;
    public event EventHandler? OpenSettingsRequested;
    public event EventHandler? RebuildIndexRequested;
    public event EventHandler? TogglePauseClipboardRequested;
    public event EventHandler? ExitRequested;

    public TrayIconService(LocalizationManager localizationManager)
    {
        _loc = localizationManager;
        _loc.LanguageChanged += (_, _) => ApplyLocalizedLabels();
    }

    public void Initialize(bool clipboardPaused)
    {
        if (_notifyIcon is not null) return;
        _isClipboardPaused = clipboardPaused;

        Icon? trayIcon = LoadEmbeddedIcon();

        var menu = new ContextMenuStrip();
        _openItem = new ToolStripMenuItem(string.Empty, null, (_, _) => OpenLauncherRequested?.Invoke(this, EventArgs.Empty));
        _clipboardItem = new ToolStripMenuItem(string.Empty, null, (_, _) => OpenClipboardRequested?.Invoke(this, EventArgs.Empty));
        _settingsItem = new ToolStripMenuItem(string.Empty, null, (_, _) => OpenSettingsRequested?.Invoke(this, EventArgs.Empty));
        _pauseClipboardItem = new ToolStripMenuItem(string.Empty, null, (_, _) => TogglePauseClipboardRequested?.Invoke(this, EventArgs.Empty));
        _rebuildItem = new ToolStripMenuItem(string.Empty, null, (_, _) => RebuildIndexRequested?.Invoke(this, EventArgs.Empty));
        _exitItem = new ToolStripMenuItem(string.Empty, null, (_, _) => ExitRequested?.Invoke(this, EventArgs.Empty));

        menu.Items.Add(_openItem);
        menu.Items.Add(_clipboardItem);
        menu.Items.Add(_settingsItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_pauseClipboardItem);
        menu.Items.Add(_rebuildItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(_exitItem);

        _notifyIcon = new NotifyIcon
        {
            Icon = trayIcon ?? SystemIcons.Application,
            Text = "Shortcut (Alt + Space)",
            ContextMenuStrip = menu,
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left)
            {
                OpenLauncherRequested?.Invoke(this, EventArgs.Empty);
            }
        };

        ApplyLocalizedLabels();
    }

    public void UpdateTooltip(string hotkeyDisplay)
    {
        if (_notifyIcon is not null)
        {
            string tip = $"Shortcut ({hotkeyDisplay})";
            _notifyIcon.Text = tip.Length > 63 ? tip[..63] : tip;
        }
    }

    public void UpdateClipboardPausedState(bool isPaused)
    {
        _isClipboardPaused = isPaused;
        if (_pauseClipboardItem is not null)
        {
            _pauseClipboardItem.Text = _loc.Get(isPaused ? "Loc_Tray_ResumeClipboard" : "Loc_Tray_PauseClipboard");
        }
    }

    private void ApplyLocalizedLabels()
    {
        if (_openItem is null) return;
        _openItem.Text = _loc.Get("Loc_Tray_Open", "Open Shortcut");
        _clipboardItem!.Text = _loc.Get("Loc_Tray_Clipboard", "Clipboard History");
        _settingsItem!.Text = _loc.Get("Loc_Tray_Settings", "Settings");
        _pauseClipboardItem!.Text = _loc.Get(_isClipboardPaused ? "Loc_Tray_ResumeClipboard" : "Loc_Tray_PauseClipboard");
        _rebuildItem!.Text = _loc.Get("Loc_Tray_RebuildIndex", "Rebuild Search Index");
        _exitItem!.Text = _loc.Get("Loc_Tray_Exit", "Exit Shortcut");
    }

    private static Icon? LoadEmbeddedIcon()
    {
        try
        {
            var uri = new Uri("pack://application:,,,/Assets/Shortcut.ico", UriKind.Absolute);
            var streamInfo = System.Windows.Application.GetResourceStream(uri);
            if (streamInfo is not null)
            {
                using Stream s = streamInfo.Stream;
                return new Icon(s);
            }
        }
        catch { }

        return null;
    }

    public void Dispose()
    {
        if (_notifyIcon is not null)
        {
            _notifyIcon.Visible = false;
            _notifyIcon.Dispose();
            _notifyIcon = null;
        }
    }
}
