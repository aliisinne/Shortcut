using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;
using Shortcut.Core.Search;

namespace Shortcut.Infrastructure.Providers;

public sealed class QuickCommandsProvider : ISearchProvider
{
    private readonly ISystemLauncher _launcher;
    private readonly ISettingsService _settingsService;
    private readonly List<SearchItem> _commands;

    public QuickCommandsProvider(ISystemLauncher launcher, ISettingsService settingsService)
    {
        _launcher = launcher;
        _settingsService = settingsService;
        _commands = BuildCommands();
    }

    public string ProviderId => "builtin.commands";
    public string DisplayName => "Quick Commands";
    public int Priority => 85;

    public bool SupportsScope(SearchScope scope) =>
        scope is SearchScope.All or SearchScope.Commands;

    public IReadOnlyList<SearchItem> AllCommands => _commands;

    public Task<IReadOnlyList<SearchItem>> SearchAsync(SearchQuery query, CancellationToken cancellationToken)
    {
        if (query.IsEmpty)
        {
            return Task.FromResult<IReadOnlyList<SearchItem>>(Array.Empty<SearchItem>());
        }

        bool confirmRisky = _settingsService.Current.Privacy.ConfirmRiskyCommands;

        // If user typed `>` with no extra text, list all quick commands cleanly
        if (query.Scope == SearchScope.Commands && !query.HasSearchTerms)
        {
            var all = _commands
                .Select((c, idx) => WithConfirmationPolicy(c, confirmRisky, 600 - idx))
                .ToList();
            return Task.FromResult<IReadOnlyList<SearchItem>>(all);
        }

        bool allowTypos = _settingsService.Current.Search.EnableFuzzyTypoTolerance;
        var results = new List<SearchItem>();

        foreach (var cmd in _commands)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var match = FuzzyMatcher.MatchAcrossFields(query.SearchText, cmd.Title, cmd.Subtitle, cmd.Keywords, allowTypos);
            if (match.IsMatch)
            {
                results.Add(WithConfirmationPolicy(cmd, confirmRisky, match.Score, match.MatchedIndices));
            }
        }

        return Task.FromResult<IReadOnlyList<SearchItem>>(results);
    }

    private static SearchItem WithConfirmationPolicy(SearchItem template, bool confirmRisky, double score, IReadOnlyList<int>? indices = null)
    {
        return new SearchItem
        {
            Id = template.Id,
            Title = template.Title,
            Subtitle = template.Subtitle,
            Category = template.Category,
            CategoryLabel = template.CategoryLabel,
            Target = template.Target,
            Arguments = template.Arguments,
            IconPath = template.IconPath,
            Glyph = template.Glyph,
            Keywords = template.Keywords,
            ProviderId = template.ProviderId,
            CanPin = template.CanPin,
            RequiresConfirmation = template.RequiresConfirmation && confirmRisky,
            ConfirmationTitle = template.ConfirmationTitle,
            ConfirmationMessage = template.ConfirmationMessage,
            BasePriority = template.BasePriority,
            Score = score,
            TitleMatchIndices = indices ?? Array.Empty<int>(),
            ExecuteAsync = template.ExecuteAsync,
            SecondaryActions = template.SecondaryActions
        };
    }

    private List<SearchItem> BuildCommands()
    {
        var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var downloads = Path.Combine(userProfile, "Downloads");
        var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        var pictures = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var startup = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
        var temp = Path.GetTempPath();

        return new List<SearchItem>
        {
            // Core System Commands
            Cmd("cmd:lock", "Lock Computer", "Lock your Windows session immediately", "\uE72E",
                new[] { "lock", "kilitle", "ekrani kilitle", "bilgisayari kilitle", "win+l", "security" },
                ct => _launcher.LockWorkstationAsync(ct), basePriority: 115),

            Cmd("cmd:calculator", "Calculator", "Open Windows Calculator", "\uE8EF",
                new[] { "calc", "calculator", "hesap makinesi", "hesap", "math" },
                ct => _launcher.OpenTargetAsync("calc.exe", null, false, ct), basePriority: 110),

            Cmd("cmd:settings", "Windows Settings", "Open the Windows Settings app", "\uE713",
                new[] { "settings", "ayarlar", "windows ayarlar", "preferences", "system" },
                ct => _launcher.OpenTargetAsync("ms-settings:", null, false, ct), basePriority: 115),

            Cmd("cmd:sound", "Sound Settings", "Manage audio output, input, and volume mixer", "\uE767",
                new[] { "sound", "audio", "volume", "ses", "ses ayarlari", "hoparlor", "mikrofon" },
                ct => _launcher.OpenTargetAsync("ms-settings:sound", null, false, ct), basePriority: 112),

            Cmd("cmd:taskmgr", "Task Manager", "Monitor running processes and system performance", "\uE9D9",
                new[] { "task manager", "taskmgr", "gorev yoneticisi", "processes", "cpu", "ram" },
                ct => _launcher.OpenTargetAsync("taskmgr.exe", null, false, ct), basePriority: 115),

            Cmd("cmd:recyclebin", "Recycle Bin", "Open the Windows Recycle Bin", "\uE74D",
                new[] { "recycle bin", "trash", "geri donusum", "geri donusum kutusu", "cop kutusu" },
                ct => _launcher.OpenTargetAsync("shell:RecycleBinFolder", null, false, ct), basePriority: 110),

            Cmd("cmd:empty_recyclebin", "Empty Recycle Bin", "Permanently delete all items in the Recycle Bin", "\uE74D",
                new[] { "empty recycle bin", "clear trash", "geri donusum bosalt", "copu bosalt" },
                ct => _launcher.EmptyRecycleBinAsync(ct),
                requiresConfirmation: true,
                confirmationTitle: "Empty Recycle Bin?",
                confirmationMessage: "All files currently in the Recycle Bin will be permanently deleted and cannot be recovered.",
                basePriority: 55),

            // Additional Windows Settings & Utilities
            Cmd("cmd:display", "Display Settings", "Resolution, scale, night light, and multiple displays", "\uE7F4",
                new[] { "display", "monitor", "screen", "ekran", "ekran ayarlari", "cozunurluk" },
                ct => _launcher.OpenTargetAsync("ms-settings:display", null, false, ct)),

            Cmd("cmd:network", "Network & Internet Settings", "Wi-Fi, Ethernet, VPN, and proxy settings", "\uE701",
                new[] { "network", "wifi", "internet", "ag", "ag ayarlari", "vpn" },
                ct => _launcher.OpenTargetAsync("ms-settings:network", null, false, ct)),

            Cmd("cmd:bluetooth", "Bluetooth & Devices", "Pair and manage Bluetooth devices and printers", "\uE702",
                new[] { "bluetooth", "devices", "cihazlar", "kulaklik", "mouse" },
                ct => _launcher.OpenTargetAsync("ms-settings:bluetooth", null, false, ct)),

            Cmd("cmd:apps_settings", "Installed Apps", "View, repair, or uninstall Windows applications", "\uE71D",
                new[] { "installed apps", "programs", "uninstall", "uygulamalar", "program kaldir" },
                ct => _launcher.OpenTargetAsync("ms-settings:appsfeatures", null, false, ct)),

            Cmd("cmd:windows_update", "Windows Update", "Check for system updates and security patches", "\uE895",
                new[] { "update", "windows update", "guncelleme", "guncelle" },
                ct => _launcher.OpenTargetAsync("ms-settings:windowsupdate", null, false, ct)),

            Cmd("cmd:control_panel", "Control Panel", "Open classic Windows Control Panel", "\uE90F",
                new[] { "control panel", "denetim masasi", "control" },
                ct => _launcher.OpenTargetAsync("control.exe", null, false, ct)),

            Cmd("cmd:devmgmt", "Device Manager", "Inspect hardware devices and drivers", "\uE964",
                new[] { "device manager", "aygit yoneticisi", "drivers", "hardware" },
                ct => _launcher.OpenTargetAsync("devmgmt.msc", null, false, ct)),

            Cmd("cmd:snipping", "Snipping Tool", "Capture a screenshot of your screen", "\uE722",
                new[] { "screenshot", "snip", "ekran goruntusu", "ekran alintisi" },
                ct => _launcher.OpenTargetAsync("ms-screenclip:", null, false, ct)),

            Cmd("cmd:terminal", "Windows PowerShell", "Open a new PowerShell command window", "\uE756",
                new[] { "terminal", "powershell", "cmd", "console", "komut istemi" },
                ct => _launcher.OpenTargetAsync("powershell.exe", null, false, ct)),

            // System Folders
            FolderCmd("cmd:folder_downloads", "Downloads Folder", downloads, new[] { "downloads", "indirilenler", "folder" }),
            FolderCmd("cmd:folder_documents", "Documents Folder", documents, new[] { "documents", "belgeler", "docs", "folder" }),
            FolderCmd("cmd:folder_desktop", "Desktop Folder", desktop, new[] { "desktop", "masaustu", "folder" }),
            FolderCmd("cmd:folder_pictures", "Pictures Folder", pictures, new[] { "pictures", "resimler", "photos", "folder" }),
            FolderCmd("cmd:folder_profile", "User Profile Folder", userProfile, new[] { "user", "home", "profile", "kullanici" }),
            FolderCmd("cmd:folder_appdata", "AppData (Roaming)", appData, new[] { "appdata", "roaming", "%appdata%" }),
            FolderCmd("cmd:folder_localappdata", "AppData (Local)", localAppData, new[] { "localappdata", "local", "%localappdata%" }),
            FolderCmd("cmd:folder_temp", "Temp Folder", temp, new[] { "temp", "%temp%", "temporary" }),
            FolderCmd("cmd:folder_startup", "Startup Folder", startup, new[] { "startup", "baslangic", "autostart" }),

            // Power Options (ALL require explicit confirmation!)
            Cmd("cmd:power_sleep", "Sleep", "Put this computer into low-power sleep mode", "\uE708",
                new[] { "sleep", "uyku", "uyku modu", "suspend", "power", "guc" },
                ct => _launcher.ExecutePowerActionAsync(PowerAction.Sleep, ct),
                requiresConfirmation: true,
                confirmationTitle: "Put computer to sleep?",
                confirmationMessage: "Your session will stay in memory and the computer will enter sleep mode.",
                basePriority: 60),

            Cmd("cmd:power_signout", "Sign Out", "Close all apps and sign out of your Windows account", "\uE7E8",
                new[] { "sign out", "log off", "logout", "oturumu kapat", "cikis", "power", "guc" },
                ct => _launcher.ExecutePowerActionAsync(PowerAction.SignOut, ct),
                requiresConfirmation: true,
                confirmationTitle: "Sign out of Windows?",
                confirmationMessage: "All open applications will close. Make sure your work is saved before signing out.",
                basePriority: 58),

            Cmd("cmd:power_restart", "Restart Computer", "Close all apps and restart Windows", "\uE777",
                new[] { "restart", "reboot", "yeniden baslat", "power", "guc" },
                ct => _launcher.ExecutePowerActionAsync(PowerAction.Restart, ct),
                requiresConfirmation: true,
                confirmationTitle: "Restart your computer?",
                confirmationMessage: "Unsaved changes in open apps may be lost. Are you sure you want to restart Windows now?",
                basePriority: 58),

            Cmd("cmd:power_shutdown", "Shut Down Computer", "Close all apps and turn off your computer", "\uE7E8",
                new[] { "shutdown", "shut down", "power off", "bilgisayari kapat", "kapat", "power", "guc" },
                ct => _launcher.ExecutePowerActionAsync(PowerAction.Shutdown, ct),
                requiresConfirmation: true,
                confirmationTitle: "Shut down your computer?",
                confirmationMessage: "Unsaved changes in open apps may be lost. Are you sure you want to shut down Windows now?",
                basePriority: 58)
        };
    }

    private SearchItem Cmd(
        string id,
        string title,
        string subtitle,
        string glyph,
        string[] keywords,
        Func<CancellationToken, Task<ExecutionResult>> action,
        bool requiresConfirmation = false,
        string? confirmationTitle = null,
        string? confirmationMessage = null,
        double basePriority = 95)
    {
        return new SearchItem
        {
            Id = id,
            Title = title,
            Subtitle = subtitle,
            Category = SearchCategory.Command,
            CategoryLabel = requiresConfirmation ? "Power / System" : "Command",
            Target = id,
            Glyph = glyph,
            Keywords = keywords,
            ProviderId = ProviderId,
            CanPin = !requiresConfirmation,
            RequiresConfirmation = requiresConfirmation,
            ConfirmationTitle = confirmationTitle,
            ConfirmationMessage = confirmationMessage,
            BasePriority = basePriority,
            ExecuteAsync = action
        };
    }

    private SearchItem FolderCmd(string id, string title, string path, string[] keywords)
    {
        return new SearchItem
        {
            Id = id,
            Title = title,
            Subtitle = path,
            Category = SearchCategory.Folder,
            CategoryLabel = "System Folder",
            Target = path,
            IconPath = path,
            Glyph = "\uE8B7",
            Keywords = keywords,
            ProviderId = ProviderId,
            CanPin = true,
            BasePriority = 50,
            ExecuteAsync = ct => _launcher.OpenTargetAsync(path, null, false, ct),
            SecondaryActions = new[]
            {
                new SearchAction
                {
                    Id = "copy_path",
                    Label = "Copy folder path",
                    ShortcutHint = "Ctrl+C",
                    Glyph = "\uE8C8",
                    ExecuteAsync = ct => _launcher.CopyTextToClipboardAsync(path, ct)
                }
            }
        };
    }
}
