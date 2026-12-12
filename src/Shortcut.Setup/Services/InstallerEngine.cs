using System.Diagnostics;
using System.IO.Compression;
using System.Reflection;
using System.Text.Json;
using Microsoft.Win32;

namespace Shortcut.Setup.Services;

public sealed class InstallerEngine
{
    public const string AppVersion = "1.0.0";
    public const string PublisherName = "Shortcut (aliisinne)";
    public const string PayloadResourceName = "ShortcutPayload.gz";
    private const string StartupRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string UninstallKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\Shortcut";
    private const long RequiredFreeBytes = 220L * 1024L * 1024L; // 220 MB safety headroom

    public static string MitLicenseText => """
        MIT License

        Copyright (c) 2026 aliisinne

        Permission is hereby granted, free of charge, to any person obtaining a copy
        of this software and associated documentation files (the "Software"), to deal
        in the Software without restriction, including without limitation the rights
        to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
        copies of the Software, and to permit persons to whom the Software is
        furnished to do so, subject to the following conditions:

        The above copyright notice and this permission notice shall be included in all
        copies or substantial portions of the Software.

        THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
        IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
        FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
        AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
        LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
        OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
        SOFTWARE.
        """;

    public static InstallValidationResult ValidateInstallDirectory(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return new InstallValidationResult(false, "Please choose a valid installation directory.");
        }

        string trimmed = path.Trim();
        if (!Path.IsPathRooted(trimmed))
        {
            return new InstallValidationResult(false, "Installation path must be an absolute path (e.g., C:\\Users\\...\\Shortcut).");
        }

        try
        {
            string? root = Path.GetPathRoot(trimmed);
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                return new InstallValidationResult(false, $"Target drive '{root}' is not available.");
            }

            var drive = new DriveInfo(root);
            if (drive.IsReady && drive.AvailableFreeSpace < RequiredFreeBytes)
            {
                long availMb = drive.AvailableFreeSpace / (1024 * 1024);
                return new InstallValidationResult(false, $"Insufficient disk space on {root} ({availMb} MB available, 220 MB required).");
            }

            return new InstallValidationResult(true, null);
        }
        catch (Exception ex)
        {
            return new InstallValidationResult(false, $"Invalid installation path: {ex.Message}");
        }
    }

    public static bool HasEmbeddedPayload()
    {
        var asm = typeof(InstallerEngine).Assembly;
        return asm.GetManifestResourceInfo(PayloadResourceName) is not null;
    }

    public async Task<InstallResult> InstallAsync(
        SetupOptions options,
        IProgress<(int Percent, string StatusKey)>? progress = null,
        Stream? overrideGzipPayload = null,
        bool skipSystemIntegrations = false,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateInstallDirectory(options.InstallDirectory);
        if (!validation.IsValid)
        {
            return new InstallResult(false, null, validation.ErrorMessage);
        }

        string installDir = options.InstallDirectory.Trim();
        string targetExe = Path.Combine(installDir, "Shortcut.exe");

        try
        {
            progress?.Report((8, "Progress_Stopping"));
            if (!skipSystemIntegrations)
            {
                await StopRunningShortcutProcessesAsync(cancellationToken).ConfigureAwait(false);
            }

            progress?.Report((18, "Progress_Preparing"));
            Directory.CreateDirectory(installDir);

            progress?.Report((25, "Progress_Extracting"));
            await ExtractPayloadAsync(targetExe, overrideGzipPayload, p =>
            {
                int mapped = 25 + (int)(p * 0.48); // 25% -> 73%
                progress?.Report((mapped, "Progress_Extracting"));
            }, cancellationToken).ConfigureAwait(false);

            // Copy self as uninstaller for Windows Settings -> Installed Apps
            string uninstallerPath = Path.Combine(installDir, "UninstallShortcut.exe");
            if (!skipSystemIntegrations)
            {
                progress?.Report((78, "Progress_Uninstaller"));
                string? currentExe = Environment.ProcessPath;
                if (!string.IsNullOrWhiteSpace(currentExe) &&
                    File.Exists(currentExe) &&
                    !currentExe.Equals(uninstallerPath, StringComparison.OrdinalIgnoreCase) &&
                    currentExe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(currentExe, uninstallerPath, overwrite: true);
                }
            }

            // Create Windows Shortcuts
            progress?.Report((85, "Progress_Shortcuts"));
            if (!skipSystemIntegrations)
            {
                if (options.CreateStartMenuShortcut)
                {
                    string startMenuLnk = GetStartMenuShortcutPath();
                    ShellShortcutCreator.CreateShortcut(startMenuLnk, targetExe, "Shortcut — Fast native Windows desktop launcher");
                }

                if (options.CreateDesktopShortcut)
                {
                    string desktopLnk = GetDesktopShortcutPath();
                    ShellShortcutCreator.CreateShortcut(desktopLnk, targetExe, "Shortcut — Fast native Windows desktop launcher");
                }
            }

            // Registry startup + Installed Apps registration + initial language/startup preference
            progress?.Report((93, "Progress_Configuring"));
            if (!skipSystemIntegrations)
            {
                ApplyStartupRegistration(targetExe, options.StartWithWindows);

                if (options.RegisterInInstalledApps)
                {
                    long installedKb = File.Exists(targetExe) ? new FileInfo(targetExe).Length / 1024 : 160000;
                    RegisterUninstallEntry(installDir, targetExe, File.Exists(uninstallerPath) ? uninstallerPath : targetExe, installedKb);
                }

                SeedInitialUserPreferences(options.Language, options.StartWithWindows);
            }

            progress?.Report((100, "Progress_Done"));
            return new InstallResult(true, targetExe, null);
        }
        catch (OperationCanceledException)
        {
            return new InstallResult(false, null, "Installation was cancelled.");
        }
        catch (Exception ex)
        {
            return new InstallResult(false, null, ex.Message);
        }
    }

    public async Task<(bool Success, string? ErrorMessage)> UninstallAsync(
        string? installDir,
        bool removeUserData,
        IProgress<(int Percent, string StatusKey)>? progress = null,
        bool skipSystemIntegrations = false,
        CancellationToken cancellationToken = default)
    {
        try
        {
            string targetDir = !string.IsNullOrWhiteSpace(installDir)
                ? installDir
                : GetRegisteredInstallLocation() ?? SetupOptions.GetDefaultInstallDirectory();

            progress?.Report((15, "Uninstall_Stopping"));
            if (!skipSystemIntegrations)
            {
                await StopRunningShortcutProcessesAsync(cancellationToken).ConfigureAwait(false);
            }

            progress?.Report((40, "Uninstall_Shortcuts"));
            if (!skipSystemIntegrations)
            {
                TryDeleteFile(GetDesktopShortcutPath());
                TryDeleteFile(GetStartMenuShortcutPath());
                RemoveRegistryEntries();
            }

            progress?.Report((70, "Uninstall_Files"));
            if (Directory.Exists(targetDir))
            {
                TryDeleteFile(Path.Combine(targetDir, "Shortcut.exe"));

                string? selfExe = Environment.ProcessPath;
                bool runningFromTargetDir = !string.IsNullOrWhiteSpace(selfExe) &&
                    selfExe.StartsWith(targetDir, StringComparison.OrdinalIgnoreCase);

                if (runningFromTargetDir)
                {
                    // Schedule silent cleanup of the uninstaller directory right after process exits
                    ScheduleDeferredDirectoryCleanup(targetDir);
                }
                else
                {
                    TryDeleteDirectory(targetDir);
                }
            }

            if (removeUserData && !skipSystemIntegrations)
            {
                progress?.Report((90, "Uninstall_UserData"));
                string dataDir = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "Shortcut");
                TryDeleteDirectory(dataDir);
            }

            progress?.Report((100, "Uninstall_Done"));
            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
    }

    public static string? GetRegisteredInstallLocation()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(UninstallKeyPath, writable: false);
            return key?.GetValue("InstallLocation") as string;
        }
        catch
        {
            return null;
        }
    }

    public static string GetDesktopShortcutPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Shortcut.lnk");

    public static string GetStartMenuShortcutPath() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Shortcut.lnk");

    private static async Task ExtractPayloadAsync(
        string targetExePath,
        Stream? overrideGzipPayload,
        Action<double> onFraction,
        CancellationToken ct)
    {
        Stream? rawStream = overrideGzipPayload;
        bool ownsStream = false;

        if (rawStream is null)
        {
            var asm = typeof(InstallerEngine).Assembly;
            rawStream = asm.GetManifestResourceStream(PayloadResourceName);
            ownsStream = rawStream is not null;
        }

        if (rawStream is not null)
        {
            try
            {
                long totalCompressed = rawStream.CanSeek ? rawStream.Length : 0;
                string tempFile = targetExePath + ".installing";

                await using (var gz = new GZipStream(rawStream, CompressionMode.Decompress, leaveOpen: !ownsStream))
                await using (var output = new FileStream(tempFile, FileMode.Create, FileAccess.Write, FileShare.None, 131072, useAsync: true))
                {
                    byte[] buffer = new byte[131072];
                    int read;
                    while ((read = await gz.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                    {
                        await output.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
                        if (totalCompressed > 0 && rawStream.CanSeek)
                        {
                            double frac = Math.Clamp((double)rawStream.Position / totalCompressed, 0.0, 1.0);
                            onFraction(frac);
                        }
                    }
                }

                File.Move(tempFile, targetExePath, overwrite: true);
                onFraction(1.0);
                return;
            }
            finally
            {
                if (ownsStream) rawStream.Dispose();
            }
        }

        // Dev fallback: check adjacent Shortcut.exe when embedded payload isn't packed yet
        string adjacentExe = Path.Combine(AppContext.BaseDirectory, "Shortcut.exe");
        if (File.Exists(adjacentExe))
        {
            File.Copy(adjacentExe, targetExePath, overwrite: true);
            onFraction(1.0);
            return;
        }

        throw new FileNotFoundException("Embedded Shortcut application payload was not found inside the installer.");
    }

    private static async Task StopRunningShortcutProcessesAsync(CancellationToken ct)
    {
        foreach (var proc in Process.GetProcessesByName("Shortcut"))
        {
            try
            {
                if (proc.Id == Environment.ProcessId) continue;
                proc.CloseMainWindow();
                if (!proc.WaitForExit(1500))
                {
                    proc.Kill(entireProcessTree: true);
                    proc.WaitForExit(2000);
                }
            }
            catch { }
            finally
            {
                proc.Dispose();
            }
        }
        await Task.Delay(250, ct).ConfigureAwait(false);
    }

    private static void ApplyStartupRegistration(string exePath, bool enable)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(StartupRunKey, writable: true);
            if (key is null) return;
            if (enable)
            {
                key.SetValue("Shortcut", $"\"{exePath}\" --minimized", RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue("Shortcut", throwOnMissingValue: false);
            }
        }
        catch { }
    }

    private static void RegisterUninstallEntry(string installDir, string exePath, string uninstallerPath, long sizeKb)
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(UninstallKeyPath, writable: true);
            if (key is null) return;

            key.SetValue("DisplayName", "Shortcut");
            key.SetValue("DisplayVersion", AppVersion);
            key.SetValue("Publisher", PublisherName);
            key.SetValue("DisplayIcon", exePath);
            key.SetValue("InstallLocation", installDir);
            key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            key.SetValue("URLInfoAbout", "https://github.com/aliisinne/Shortcut");
            key.SetValue("UninstallString", $"\"{uninstallerPath}\" --uninstall");
            key.SetValue("QuietUninstallString", $"\"{uninstallerPath}\" --uninstall --quiet");
            key.SetValue("EstimatedSize", (int)Math.Min(sizeKb, int.MaxValue), RegistryValueKind.DWord);
            key.SetValue("NoModify", 1, RegistryValueKind.DWord);
            key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        catch { }
    }

    private static void RemoveRegistryEntries()
    {
        try
        {
            using var runKey = Registry.CurrentUser.OpenSubKey(StartupRunKey, writable: true);
            runKey?.DeleteValue("Shortcut", throwOnMissingValue: false);
        }
        catch { }

        try
        {
            Registry.CurrentUser.DeleteSubKeyTree(UninstallKeyPath, throwOnMissingSubKey: false);
        }
        catch { }
    }

    private static void SeedInitialUserPreferences(string language, bool startWithWindows)
    {
        try
        {
            string dataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Shortcut");
            Directory.CreateDirectory(dataDir);
            string settingsPath = Path.Combine(dataDir, "settings.json");

            if (!File.Exists(settingsPath))
            {
                var seed = new Dictionary<string, object>
                {
                    ["Language"] = language,
                    ["LaunchAtStartup"] = startWithWindows
                };
                string json = JsonSerializer.Serialize(seed, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(settingsPath, json);
            }
        }
        catch { }
    }

    private static void ScheduleDeferredDirectoryCleanup(string dir)
    {
        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = "cmd.exe",
                Arguments = $"/c ping 127.0.0.1 -n 3 > nul & rmdir /s /q \"{dir}\"",
                CreateNoWindow = true,
                UseShellExecute = false
            });
        }
        catch { }
    }

    private static void TryDeleteFile(string path)
    {
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static void TryDeleteDirectory(string path)
    {
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); } catch { }
    }
}
