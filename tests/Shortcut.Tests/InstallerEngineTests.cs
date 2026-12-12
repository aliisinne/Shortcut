using System.IO.Compression;
using System.Text;
using Shortcut.Setup.Services;

namespace Shortcut.Tests;

public sealed class InstallerEngineTests : IDisposable
{
    private readonly string _tempDir;

    public InstallerEngineTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "Shortcut_SetupTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void SetupLocalization_AllFourLanguagesHaveCompleteKeyParity()
    {
        var en = SetupLocalization.GetDictionary("en");
        Assert.True(en.Count >= 55);

        foreach (var lang in SetupLocalization.Languages)
        {
            var dict = SetupLocalization.GetDictionary(lang.Code);
            var missing = en.Keys.Except(dict.Keys).ToList();
            var extra = dict.Keys.Except(en.Keys).ToList();

            Assert.True(missing.Count == 0, $"Setup language '{lang.Code}' missing keys: {string.Join(", ", missing)}");
            Assert.True(extra.Count == 0, $"Setup language '{lang.Code}' has extra keys: {string.Join(", ", extra)}");
            Assert.All(dict.Values, v => Assert.False(string.IsNullOrWhiteSpace(v)));
        }
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("relative\\path", false)]
    [InlineData(@"Z:\DefinitelyMissingDrive999\Shortcut", false)]
    public void ValidateInstallDirectory_RejectsInvalidPaths(string path, bool expectedValid)
    {
        var res = InstallerEngine.ValidateInstallDirectory(path);
        Assert.Equal(expectedValid, res.IsValid);
    }

    [Fact]
    public void ValidateInstallDirectory_AcceptsValidTempPath()
    {
        var res = InstallerEngine.ValidateInstallDirectory(Path.Combine(_tempDir, "Shortcut"));
        Assert.True(res.IsValid, res.ErrorMessage);
    }

    [Fact]
    public async Task InstallAndUninstall_ExtractsGzipPayloadAccuratelyAndCleansUp()
    {
        byte[] samplePayload = Encoding.UTF8.GetBytes("SHORTCUT_BINARY_PAYLOAD_VERIFICATION_DATA_" + new string('X', 8192));
        using var gzStream = new MemoryStream();
        using (var gz = new GZipStream(gzStream, CompressionLevel.Optimal, leaveOpen: true))
        {
            gz.Write(samplePayload, 0, samplePayload.Length);
        }
        gzStream.Position = 0;

        string targetDir = Path.Combine(_tempDir, "InstallTarget");
        var options = new SetupOptions
        {
            InstallDirectory = targetDir,
            StartWithWindows = true,
            CreateDesktopShortcut = true,
            CreateStartMenuShortcut = true,
            Language = "tr"
        };

        var reported = new List<int>();
        var progress = new Progress<(int Percent, string StatusKey)>(p => reported.Add(p.Percent));

        var engine = new InstallerEngine();
        var installResult = await engine.InstallAsync(
            options,
            progress,
            overrideGzipPayload: gzStream,
            skipSystemIntegrations: true);

        Assert.True(installResult.Success, installResult.ErrorMessage);
        Assert.NotNull(installResult.InstalledExePath);
        Assert.True(File.Exists(installResult.InstalledExePath));

        byte[] extracted = await File.ReadAllBytesAsync(installResult.InstalledExePath!);
        Assert.Equal(samplePayload, extracted);

        // Now uninstall and verify full cleanup
        var uninstallResult = await engine.UninstallAsync(
            targetDir,
            removeUserData: false,
            skipSystemIntegrations: true);

        Assert.True(uninstallResult.Success, uninstallResult.ErrorMessage);
        Assert.False(File.Exists(installResult.InstalledExePath));
        Assert.False(Directory.Exists(targetDir));
    }

    [Fact]
    public void ShellShortcutCreator_CreatesValidWindowsLnkFile()
    {
        string lnkPath = Path.Combine(_tempDir, "TestShortcut.lnk");
        string dummyTarget = Path.Combine(_tempDir, "Shortcut.exe");
        File.WriteAllText(dummyTarget, "stub");

        ShellShortcutCreator.CreateShortcut(lnkPath, dummyTarget, "Shortcut Launcher Test");

        Assert.True(File.Exists(lnkPath));
        Assert.True(new FileInfo(lnkPath).Length > 100);
    }

    [Fact]
    public void MitLicenseText_ContainsOfficialMitTerms()
    {
        Assert.Contains("MIT License", InstallerEngine.MitLicenseText);
        Assert.Contains("Permission is hereby granted, free of charge", InstallerEngine.MitLicenseText);
    }

    public void Dispose()
    {
        try { Directory.Delete(_tempDir, recursive: true); } catch { }
    }
}
