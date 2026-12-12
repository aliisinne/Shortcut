using System.Windows;

namespace Shortcut.App.Localization;

public sealed record LanguageOption(string Code, string NativeName)
{
    public override string ToString() => NativeName;
}

public sealed class LocalizationManager
{
    public static readonly IReadOnlyList<LanguageOption> SupportedLanguages = new[]
    {
        new LanguageOption("en", "English"),
        new LanguageOption("tr", "Türkçe"),
        new LanguageOption("ru", "Русский"),
        new LanguageOption("zh-CN", "简体中文")
    };

    private ResourceDictionary? _activeDictionary;
    public string CurrentLanguage { get; private set; } = "en";
    public event EventHandler<string>? LanguageChanged;

    public void ApplyLanguage(string languageCode)
    {
        string normalized = SupportedLanguages.FirstOrDefault(
            l => l.Code.Equals(languageCode, StringComparison.OrdinalIgnoreCase))?.Code ?? "en";

        CurrentLanguage = normalized;

        var newUri = new Uri($"Localization/Strings.{normalized}.xaml", UriKind.Relative);
        var newDict = new ResourceDictionary { Source = newUri };
        _activeDictionary = newDict;

        var app = System.Windows.Application.Current;
        if (app is not null)
        {
            app.Dispatcher.Invoke(() =>
            {
                var dicts = app.Resources.MergedDictionaries;
                var existing = dicts.FirstOrDefault(d =>
                    d.Source is not null &&
                    d.Source.OriginalString.StartsWith("Localization/Strings.", StringComparison.OrdinalIgnoreCase));

                if (existing is not null)
                {
                    int idx = dicts.IndexOf(existing);
                    dicts[idx] = newDict;
                }
                else
                {
                    dicts.Add(newDict);
                }
            });
        }

        LanguageChanged?.Invoke(this, normalized);
    }

    public string Get(string key, string? fallback = null)
    {
        if (_activeDictionary is not null && _activeDictionary.Contains(key) && _activeDictionary[key] is string s)
        {
            return s;
        }

        var app = System.Windows.Application.Current;
        if (app is not null && app.TryFindResource(key) is string res)
        {
            return res;
        }

        return fallback ?? key;
    }

    public string Format(string key, params object[] args)
    {
        string template = Get(key);
        try
        {
            return string.Format(template, args);
        }
        catch
        {
            return template;
        }
    }
}
