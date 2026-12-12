namespace Shortcut.Setup.Services;

public sealed class SetupOptions
{
    public string InstallDirectory { get; set; } = GetDefaultInstallDirectory();
    public bool StartWithWindows { get; set; } = true;
    public bool CreateDesktopShortcut { get; set; } = true;
    public bool CreateStartMenuShortcut { get; set; } = true;
    public bool RegisterInInstalledApps { get; set; } = true;
    public bool LaunchAfterInstall { get; set; } = true;
    public string Language { get; set; } = "en";

    public static string GetDefaultInstallDirectory()
    {
        return Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Programs",
            "Shortcut");
    }
}

public sealed record InstallValidationResult(bool IsValid, string? ErrorMessage);
public sealed record InstallResult(bool Success, string? InstalledExePath, string? ErrorMessage);
