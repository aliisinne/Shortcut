using System.Diagnostics;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Interop;
using Shortcut.Core.Abstractions;

namespace Shortcut.Infrastructure.Windows;

public static partial class ClipboardPrivacyFilter
{
    public static bool ShouldExcludeByApp(string? sourceApp, IReadOnlyList<string>? excludedApps)
    {
        if (string.IsNullOrWhiteSpace(sourceApp) || excludedApps is null || excludedApps.Count == 0)
        {
            return false;
        }

        foreach (string app in excludedApps)
        {
            if (!string.IsNullOrWhiteSpace(app) &&
                sourceApp.Contains(app.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public static bool LooksSensitive(string content)
    {
        if (string.IsNullOrWhiteSpace(content)) return false;
        string trimmed = content.Trim();

        // Private keys / certificates
        if (trimmed.Contains("-----BEGIN", StringComparison.Ordinal) &&
            trimmed.Contains("PRIVATE KEY-----", StringComparison.Ordinal))
        {
            return true;
        }

        // Known secret token prefixes (GitHub, OpenAI, Stripe, AWS, Slack, Google API)
        if (KnownSecretPrefixRegex().IsMatch(trimmed))
        {
            return true;
        }

        // JWT tokens (3 base64url segments starting with eyJ)
        if (JwtRegex().IsMatch(trimmed))
        {
            return true;
        }

        // Credit card numbers (13-19 digits, optional spaces/hyphens, Luhn valid)
        if (trimmed.Length is >= 13 and <= 25 && CardCandidateRegex().IsMatch(trimmed))
        {
            string digits = new string(trimmed.Where(char.IsDigit).ToArray());
            if (digits.Length is >= 13 and <= 19 && PassesLuhn(digits))
            {
                return true;
            }
        }

        // High-entropy password-like single token (no whitespace, 12-64 chars, has upper+lower+digit+symbol)
        if (trimmed.Length is >= 12 and <= 64 && !trimmed.Any(char.IsWhiteSpace) &&
            !trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
            !trimmed.Contains('\\') && !trimmed.Contains('/'))
        {
            bool hasUpper = false, hasLower = false, hasDigit = false, hasSymbol = false;
            foreach (char c in trimmed)
            {
                if (char.IsUpper(c)) hasUpper = true;
                else if (char.IsLower(c)) hasLower = true;
                else if (char.IsDigit(c)) hasDigit = true;
                else hasSymbol = true;
            }

            if (hasUpper && hasLower && hasDigit && hasSymbol)
            {
                return true;
            }
        }

        return false;
    }

    private static bool PassesLuhn(string digits)
    {
        int sum = 0;
        bool alternate = false;
        for (int i = digits.Length - 1; i >= 0; i--)
        {
            int n = digits[i] - '0';
            if (alternate)
            {
                n *= 2;
                if (n > 9) n -= 9;
            }
            sum += n;
            alternate = !alternate;
        }
        return sum % 10 == 0;
    }

    [GeneratedRegex(@"(ghp_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,}|sk-[A-Za-z0-9\-_]{20,}|sk_live_[A-Za-z0-9]{16,}|AKIA[0-9A-Z]{16}|xox[baprs]-[A-Za-z0-9\-]{16,}|AIza[0-9A-Za-z\-_]{30,})")]
    private static partial Regex KnownSecretPrefixRegex();

    [GeneratedRegex(@"^eyJ[A-Za-z0-9\-_]+\.eyJ[A-Za-z0-9\-_]+\.[A-Za-z0-9\-_]+$")]
    private static partial Regex JwtRegex();

    [GeneratedRegex(@"^[\d\s\-]{13,25}$")]
    private static partial Regex CardCandidateRegex();
}

public sealed class ClipboardMonitorService : IDisposable
{
    private const string ExcludeMonitorFormat = "ExcludeClipboardContentFromMonitorProcessing";
    private const string CanIncludeInHistoryFormat = "CanIncludeInClipboardHistory";

    private readonly IClipboardRepository _repository;
    private readonly ISettingsService _settingsService;
    private HwndSource? _hwndSource;
    private bool _isListening;
    private string? _suppressedContent;
    private DateTimeOffset _suppressUntil;

    public event EventHandler? ClipboardCaptured;
    public bool IsListening => _isListening;

    public ClipboardMonitorService(IClipboardRepository repository, ISettingsService settingsService)
    {
        _repository = repository;
        _settingsService = settingsService;
    }

    public void Start()
    {
        if (_isListening) return;

        var parameters = new HwndSourceParameters("Shortcut_ClipboardHost")
        {
            Width = 0,
            Height = 0,
            WindowStyle = 0,
            ParentWindow = new IntPtr(-3) // HWND_MESSAGE
        };

        _hwndSource = new HwndSource(parameters);
        _hwndSource.AddHook(WndProc);
        _isListening = NativeMethods.AddClipboardFormatListener(_hwndSource.Handle);
    }

    public void SuppressNextCapture(string text)
    {
        _suppressedContent = text;
        _suppressUntil = DateTimeOffset.UtcNow.AddSeconds(2);
    }

    public void SetClipboardTextSafe(string text)
    {
        SuppressNextCapture(text);
        for (int attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                System.Windows.Clipboard.SetText(text);
                return;
            }
            catch
            {
                Thread.Sleep(25);
            }
        }
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == NativeMethods.WM_CLIPBOARDUPDATE)
        {
            handled = true;
            _ = HandleClipboardUpdateAsync();
        }
        return IntPtr.Zero;
    }

    private async Task HandleClipboardUpdateAsync()
    {
        var cbSettings = _settingsService.Current.Clipboard;
        if (!cbSettings.Enabled || cbSettings.IsPaused) return;

        string? text = null;
        string? sourceApp = null;

        try
        {
            // Inspect clipboard on UI thread (WndProc runs on STA UI thread)
            var dataObj = System.Windows.Clipboard.GetDataObject();
            if (dataObj is null) return;

            if (cbSettings.RespectWindowsPrivacyFormats && HasWindowsPrivacyExclusion(dataObj))
            {
                return;
            }

            if (!dataObj.GetDataPresent(System.Windows.DataFormats.UnicodeText))
            {
                return;
            }

            text = dataObj.GetData(System.Windows.DataFormats.UnicodeText) as string;
            sourceApp = TryGetClipboardSourceAppName();
        }
        catch
        {
            // Clipboard may be locked momentarily by another process
            return;
        }

        if (string.IsNullOrWhiteSpace(text)) return;
        if (text.Length > cbSettings.MaxItemCharacterLength) return;

        if (_suppressedContent is not null &&
            DateTimeOffset.UtcNow <= _suppressUntil &&
            string.Equals(text, _suppressedContent, StringComparison.Ordinal))
        {
            _suppressedContent = null;
            return;
        }

        if (ClipboardPrivacyFilter.ShouldExcludeByApp(sourceApp, cbSettings.ExcludedApps))
        {
            return;
        }

        if (cbSettings.FilterSensitivePatterns && ClipboardPrivacyFilter.LooksSensitive(text))
        {
            return;
        }

        try
        {
            await _repository.AddOrTouchAsync(text, sourceApp, cbSettings.MaxHistoryItems).ConfigureAwait(false);
            ClipboardCaptured?.Invoke(this, EventArgs.Empty);
        }
        catch
        {
            // Never crash UI on storage failure
        }
    }

    private static bool HasWindowsPrivacyExclusion(System.Windows.IDataObject dataObj)
    {
        try
        {
            if (dataObj.GetDataPresent(ExcludeMonitorFormat, false))
            {
                return true;
            }

            if (dataObj.GetDataPresent(CanIncludeInHistoryFormat, false))
            {
                object? val = dataObj.GetData(CanIncludeInHistoryFormat, false);
                if (val is MemoryStream ms && ms.Length >= 4)
                {
                    byte[] bytes = ms.ToArray();
                    int flag = BitConverter.ToInt32(bytes, 0);
                    if (flag == 0) return true;
                }
            }
        }
        catch { }

        return false;
    }

    private static string? TryGetClipboardSourceAppName()
    {
        try
        {
            IntPtr hwnd = NativeMethods.GetClipboardOwner();
            if (hwnd == IntPtr.Zero)
            {
                hwnd = NativeMethods.GetForegroundWindow();
            }

            if (hwnd == IntPtr.Zero) return null;

            NativeMethods.GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == 0) return null;

            using var proc = Process.GetProcessById((int)pid);
            return proc.ProcessName;
        }
        catch
        {
            return null;
        }
    }

    public void Dispose()
    {
        if (_hwndSource is not null)
        {
            if (_isListening)
            {
                NativeMethods.RemoveClipboardFormatListener(_hwndSource.Handle);
                _isListening = false;
            }
            _hwndSource.RemoveHook(WndProc);
            _hwndSource.Dispose();
            _hwndSource = null;
        }
    }
}
