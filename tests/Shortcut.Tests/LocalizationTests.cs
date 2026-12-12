using System.Xml.Linq;
using Shortcut.Core.Models;
using Shortcut.Infrastructure.Data;

namespace Shortcut.Tests;

public class LocalizationTests
{
    private static readonly XNamespace XamlNs = "http://schemas.microsoft.com/winfx/2006/xaml";

    [Fact]
    public void AllFourLanguages_HaveCompleteKeyParityAndNonEmptyTranslations()
    {
        string repoRoot = FindRepoRoot();
        string locDir = Path.Combine(repoRoot, "src", "Shortcut.App", "Localization");

        var byLang = new Dictionary<string, Dictionary<string, string>>();
        foreach (string lang in AppSettings.SupportedLanguages)
        {
            string file = Path.Combine(locDir, $"Strings.{lang}.xaml");
            Assert.True(File.Exists(file), $"Missing localization file: {file}");

            var doc = XDocument.Load(file);
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var elem in doc.Root!.Elements())
            {
                string? key = elem.Attribute(XamlNs + "Key")?.Value;
                Assert.False(string.IsNullOrWhiteSpace(key), $"Element missing x:Key in {file}");
                string val = elem.Value;
                Assert.False(string.IsNullOrWhiteSpace(val), $"Empty translation for '{key}' in {lang}");
                map[key!] = val;
            }

            Assert.True(map.Count >= 100, $"Expected comprehensive localization strings in {lang}, found {map.Count}");
            byLang[lang] = map;
        }

        var enKeys = byLang["en"].Keys.OrderBy(k => k).ToList();
        foreach (string lang in new[] { "tr", "ru", "zh-CN" })
        {
            var missing = enKeys.Except(byLang[lang].Keys).ToList();
            var extra = byLang[lang].Keys.Except(enKeys).ToList();

            Assert.True(missing.Count == 0, $"Language '{lang}' is missing keys: {string.Join(", ", missing)}");
            Assert.True(extra.Count == 0, $"Language '{lang}' has unexpected extra keys: {string.Join(", ", extra)}");
        }
    }

    [Theory]
    [InlineData("en", "en")]
    [InlineData("tr", "tr")]
    [InlineData("ru", "ru")]
    [InlineData("zh-CN", "zh-CN")]
    [InlineData("ZH-cn", "zh-CN")]
    [InlineData("invalid-lang", "en")]
    public async Task SettingsService_PersistsAndSanitizesLanguagePreference(string inputLang, string expectedLang)
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "Shortcut_LocTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);
        try
        {
            string file = Path.Combine(tempDir, "settings.json");
            var svc1 = new SettingsService(file);
            await svc1.LoadAsync();
            svc1.Current.Language = inputLang;
            await svc1.SaveAsync(svc1.Current);

            var svc2 = new SettingsService(file);
            await svc2.LoadAsync();
            Assert.Equal(expectedLang, svc2.Current.Language);
        }
        finally
        {
            try { Directory.Delete(tempDir, recursive: true); } catch { }
        }
    }

    private static string FindRepoRoot()
    {
        string dir = AppContext.BaseDirectory;
        while (!string.IsNullOrEmpty(dir))
        {
            if (File.Exists(Path.Combine(dir, "Shortcut.slnx")))
            {
                return dir;
            }
            dir = Directory.GetParent(dir)?.FullName ?? string.Empty;
        }
        throw new DirectoryNotFoundException("Could not locate Shortcut.slnx repository root.");
    }
}
