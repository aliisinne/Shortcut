using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Shortcut.Infrastructure.Windows;

namespace Shortcut.Infrastructure.Discovery;

public sealed class DiscoveredApp
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Target { get; init; }
    public string? Arguments { get; init; }
    public string? IconPath { get; init; }
    public string Subtitle { get; init; } = string.Empty;
    public IReadOnlyList<string> Keywords { get; init; } = Array.Empty<string>();
    public bool IsUwp { get; init; }
}

public sealed class WindowsAppDiscoveryService
{
    private static readonly string[] IgnoredNameTokens =
    {
        "uninstall", "kaldır", "kaldir", "readme", "release notes", "license", "documentation",
        "manual", "help", "website", "visit ", "check for updates", "support", "changelog",
        "eula", "setup", "installer"
    };

    private readonly SemaphoreSlim _refreshGate = new(1, 1);
    private volatile IReadOnlyList<DiscoveredApp> _apps = Array.Empty<DiscoveredApp>();

    public IReadOnlyList<DiscoveredApp> Applications => _apps;
    public int Count => _apps.Count;
    public DateTimeOffset? LastRefreshedAt { get; private set; }
    public event EventHandler? IndexUpdated;

    public async Task RefreshAsync(CancellationToken cancellationToken = default)
    {
        await _refreshGate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var discovered = await Task.Run(() => DiscoverAll(cancellationToken), cancellationToken).ConfigureAwait(false);
            _apps = discovered;
            LastRefreshedAt = DateTimeOffset.UtcNow;
            IndexUpdated?.Invoke(this, EventArgs.Empty);
        }
        finally
        {
            _refreshGate.Release();
        }
    }

    private static List<DiscoveredApp> DiscoverAll(CancellationToken ct)
    {
        var byKey = new Dictionary<string, DiscoveredApp>(StringComparer.OrdinalIgnoreCase);

        // 1. Start Menu shortcuts (highest quality metadata & icons)
        var startMenuRoots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
            Environment.GetFolderPath(Environment.SpecialFolder.Programs),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu)
        }
        .Where(p => !string.IsNullOrWhiteSpace(p) && Directory.Exists(p))
        .Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (string root in startMenuRoots)
        {
            ct.ThrowIfCancellationRequested();
            ScanShortcutDirectory(root, byKey, ct);
        }

        // 2. Shell:AppsFolder (UWP / Microsoft Store / Built-in Win11 apps)
        ct.ThrowIfCancellationRequested();
        ScanShellAppsFolder(byKey, ct);

        // 3. Registry App Paths (additional classic desktop executables)
        ct.ThrowIfCancellationRequested();
        ScanRegistryAppPaths(Registry.LocalMachine, byKey);
        ScanRegistryAppPaths(Registry.CurrentUser, byKey);

        return byKey.Values
            .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
            .ToList();
    }

    private static void ScanShortcutDirectory(string root, Dictionary<string, DiscoveredApp> byKey, CancellationToken ct)
    {
        var pending = new Stack<string>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            ct.ThrowIfCancellationRequested();
            string dir = pending.Pop();

            IEnumerable<string> subDirs;
            try { subDirs = Directory.EnumerateDirectories(dir); }
            catch { continue; }

            foreach (string sub in subDirs)
            {
                pending.Push(sub);
            }

            IEnumerable<string> files;
            try { files = Directory.EnumerateFiles(dir, "*.lnk"); }
            catch { continue; }

            foreach (string lnkPath in files)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    string displayName = Path.GetFileNameWithoutExtension(lnkPath).Trim();
                    if (ShouldIgnoreAppName(displayName)) continue;

                    var resolved = ResolveShortcut(lnkPath);
                    if (resolved is null) continue;

                    string targetExe = resolved.Value.TargetPath;
                    string args = resolved.Value.Arguments;

                    // Ignore web URLs or broken non-existent targets (except empty target which might be MSI advertised shortcut)
                    if (!string.IsNullOrWhiteSpace(targetExe))
                    {
                        string ext = Path.GetExtension(targetExe);
                        if (!ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) &&
                            !ext.Equals(".msc", StringComparison.OrdinalIgnoreCase) &&
                            !ext.Equals(".bat", StringComparison.OrdinalIgnoreCase) &&
                            !ext.Equals(".cmd", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        if (!File.Exists(targetExe))
                        {
                            continue;
                        }

                        if (ShouldIgnoreAppName(Path.GetFileNameWithoutExtension(targetExe)))
                        {
                            continue;
                        }
                    }

                    string dedupKey = displayName.ToLowerInvariant();
                    if (byKey.ContainsKey(dedupKey)) continue;

                    string exeName = !string.IsNullOrWhiteSpace(targetExe)
                        ? Path.GetFileNameWithoutExtension(targetExe)
                        : string.Empty;

                    var keywords = BuildKeywords(displayName, exeName, resolved.Value.Description);

                    byKey[dedupKey] = new DiscoveredApp
                    {
                        Id = $"app:{lnkPath.ToLowerInvariant()}",
                        Name = displayName,
                        Target = lnkPath,
                        Arguments = string.IsNullOrWhiteSpace(args) ? null : args,
                        IconPath = !string.IsNullOrWhiteSpace(targetExe) && File.Exists(targetExe) ? targetExe : lnkPath,
                        Subtitle = !string.IsNullOrWhiteSpace(targetExe) ? targetExe : lnkPath,
                        Keywords = keywords,
                        IsUwp = false
                    };
                }
                catch
                {
                    // Skip unreadable shortcuts
                }
            }
        }
    }

    private static void ScanShellAppsFolder(Dictionary<string, DiscoveredApp> byKey, CancellationToken ct)
    {
        try
        {
            Guid shellItemGuid = typeof(NativeMethods.IShellItem).GUID;
            NativeMethods.SHGetKnownFolderItem(
                NativeMethods.FOLDERID_AppsFolder,
                0,
                IntPtr.Zero,
                shellItemGuid,
                out var appsFolder);

            Guid enumGuid = typeof(NativeMethods.IEnumShellItems).GUID;
            appsFolder.BindToHandler(IntPtr.Zero, NativeMethods.BHID_EnumItems, enumGuid, out object enumObj);

            if (enumObj is not NativeMethods.IEnumShellItems enumItems) return;

            var pkeyAumid = NativeMethods.PKEY_AppUserModel_ID;
            while (enumItems.Next(1, out var item, out uint fetched) == 0 && fetched == 1)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    item.GetDisplayName(NativeMethods.SIGDN_NORMALDISPLAY, out string displayName);
                    if (string.IsNullOrWhiteSpace(displayName) || ShouldIgnoreAppName(displayName))
                    {
                        continue;
                    }

                    string? aumid = null;
                    if (item is NativeMethods.IShellItem2 item2)
                    {
                        try
                        {
                            item2.GetString(ref pkeyAumid, out aumid);
                        }
                        catch { }
                    }

                    if (string.IsNullOrWhiteSpace(aumid))
                    {
                        try
                        {
                            item.GetDisplayName(NativeMethods.SIGDN_PARSINGNAME, out aumid);
                        }
                        catch { }
                    }

                    if (string.IsNullOrWhiteSpace(aumid)) continue;

                    string dedupKey = displayName.Trim().ToLowerInvariant();
                    if (byKey.ContainsKey(dedupKey)) continue;

                    // Only add UWP/Store/packaged apps or apps with valid AUMID not already found in Start Menu
                    bool isPackaged = aumid.Contains('!');
                    string launchTarget = isPackaged || !Path.IsPathRooted(aumid)
                        ? $"shell:AppsFolder\\{aumid}"
                        : aumid;

                    string friendlySubtitle = FormatAumidSubtitle(aumid, isPackaged);
                    string? resolvedIconPath = ResolveAumidIconPath(aumid);

                    byKey[dedupKey] = new DiscoveredApp
                    {
                        Id = $"uwp:{aumid.ToLowerInvariant()}",
                        Name = displayName.Trim(),
                        Target = launchTarget,
                        IconPath = resolvedIconPath,
                        Subtitle = friendlySubtitle,
                        Keywords = BuildKeywords(displayName, aumid.Split('!')[0], null),
                        IsUwp = isPackaged
                    };
                }
                catch
                {
                    // Skip individual shell item errors
                }
                finally
                {
                    Marshal.ReleaseComObject(item);
                }
            }

            Marshal.ReleaseComObject(enumItems);
            Marshal.ReleaseComObject(appsFolder);
        }
        catch
        {
            // Shell:AppsFolder COM enumeration unavailable in restricted environments
        }
    }

    private static void ScanRegistryAppPaths(RegistryKey root, Dictionary<string, DiscoveredApp> byKey)
    {
        const string keyPath = @"SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths";
        try
        {
            using var appPathsKey = root.OpenSubKey(keyPath);
            if (appPathsKey is null) return;

            foreach (string subName in appPathsKey.GetSubKeyNames())
            {
                try
                {
                    using var sub = appPathsKey.OpenSubKey(subName);
                    string? rawPath = sub?.GetValue(null) as string;
                    if (string.IsNullOrWhiteSpace(rawPath)) continue;

                    string exePath = Environment.ExpandEnvironmentVariables(rawPath.Trim().Trim('"'));
                    if (!File.Exists(exePath) || !exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;

                    string name = Path.GetFileNameWithoutExtension(subName);
                    if (string.IsNullOrWhiteSpace(name) || ShouldIgnoreAppName(name)) continue;

                    string friendlyName = FormatFriendlyName(name);
                    string dedupKey = friendlyName.ToLowerInvariant();
                    if (byKey.ContainsKey(dedupKey)) continue;

                    // Also skip if another entry already points to the exact same executable
                    if (byKey.Values.Any(a => a.IconPath is not null && a.IconPath.Equals(exePath, StringComparison.OrdinalIgnoreCase)))
                    {
                        continue;
                    }

                    byKey[dedupKey] = new DiscoveredApp
                    {
                        Id = $"app:{exePath.ToLowerInvariant()}",
                        Name = friendlyName,
                        Target = exePath,
                        IconPath = exePath,
                        Subtitle = exePath,
                        Keywords = BuildKeywords(friendlyName, name, null),
                        IsUwp = false
                    };
                }
                catch { }
            }
        }
        catch { }
    }

    private static (string TargetPath, string Arguments, string Description)? ResolveShortcut(string lnkPath)
    {
        NativeMethods.IShellLinkW? link = null;
        try
        {
            link = (NativeMethods.IShellLinkW)new NativeMethods.ShellLink();
            ((NativeMethods.IPersistFile)link).Load(lnkPath, 0);

            var pathSb = new StringBuilder(520);
            link.GetPath(pathSb, pathSb.Capacity, IntPtr.Zero, 0);

            var argsSb = new StringBuilder(520);
            link.GetArguments(argsSb, argsSb.Capacity);

            var descSb = new StringBuilder(260);
            link.GetDescription(descSb, descSb.Capacity);

            string target = Environment.ExpandEnvironmentVariables(pathSb.ToString().Trim());
            return (target, argsSb.ToString().Trim(), descSb.ToString().Trim());
        }
        catch
        {
            return null;
        }
        finally
        {
            if (link is not null)
            {
                Marshal.ReleaseComObject(link);
            }
        }
    }

    private static bool ShouldIgnoreAppName(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length < 2) return true;
        string lower = name.ToLowerInvariant();
        foreach (string token in IgnoredNameTokens)
        {
            if (lower.Contains(token, StringComparison.Ordinal))
            {
                return true;
            }
        }
        return false;
    }

    private static string FormatAumidSubtitle(string aumid, bool isPackaged)
    {
        if (isPackaged) return "Windows App";
        string resolved = ExpandKnownFolderGuidPath(aumid);
        return resolved;
    }

    private static string? ResolveAumidIconPath(string aumid)
    {
        string expanded = ExpandKnownFolderGuidPath(aumid);
        return Path.IsPathRooted(expanded) && File.Exists(expanded) ? expanded : null;
    }

    private static string ExpandKnownFolderGuidPath(string raw)
    {
        if (!raw.StartsWith('{')) return raw;
        int close = raw.IndexOf('}');
        if (close <= 0) return raw;

        string guidStr = raw[..(close + 1)].ToUpperInvariant();
        string rest = raw[(close + 1)..].TrimStart('\\');

        string? knownRoot = guidStr switch
        {
            "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}" => Environment.SystemDirectory,
            "{F38BF404-1D43-42F2-9305-67DE0B28FC23}" => Environment.GetFolderPath(Environment.SpecialFolder.Windows),
            "{6D809377-6AF0-444B-8957-A3773F02200E}" => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            "{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}" => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
            "{905E63B6-C1BF-494E-B29C-65B732D3D21A}" => Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),
            _ => null
        };

        return knownRoot is not null ? Path.Combine(knownRoot, rest) : "Windows Application";
    }

    private static string FormatFriendlyName(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return raw;
        return char.ToUpperInvariant(raw[0]) + raw[1..];
    }

    private static IReadOnlyList<string> BuildKeywords(string displayName, string exeName, string? description)
    {
        var list = new List<string>(4);
        if (!string.IsNullOrWhiteSpace(exeName) && !exeName.Equals(displayName, StringComparison.OrdinalIgnoreCase))
        {
            list.Add(exeName);
        }

        // Acronym from multi-word name (e.g. "Visual Studio Code" -> "vsc")
        var words = displayName.Split(new[] { ' ', '-', '_' }, StringSplitOptions.RemoveEmptyEntries);
        if (words.Length >= 2)
        {
            var acronym = new string(words.Select(w => char.ToLowerInvariant(w[0])).ToArray());
            list.Add(acronym);
        }

        if (!string.IsNullOrWhiteSpace(description) && description.Length <= 80)
        {
            list.Add(description);
        }

        return list;
    }
}
