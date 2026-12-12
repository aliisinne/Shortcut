using System.Globalization;
using System.Text.RegularExpressions;
using Shortcut.Core.Abstractions;
using Shortcut.Core.Models;

namespace Shortcut.Core.Plugins;

public sealed partial class CalculatorPlugin : IShortcutPlugin
{
    private ISystemLauncher? _launcher;

    public PluginInfo Metadata { get; } = new()
    {
        Id = "plugin.calculator",
        Name = "Quick Calculator",
        Version = "1.0.0",
        Description = "Evaluates math expressions directly inside Shortcut (e.g., =24*7 or (120+45)/3).",
        Author = "Shortcut",
        TriggerPrefix = "=",
        IsBuiltIn = true,
        IsEnabled = true
    };

    public Task InitializeAsync(PluginContext context, CancellationToken cancellationToken)
    {
        _launcher = context.SystemLauncher;
        return Task.CompletedTask;
    }

    public IReadOnlyList<ISearchProvider> CreateProviders()
    {
        return new ISearchProvider[]
        {
            new CalculatorSearchProvider(() => _launcher)
        };
    }

    public void Dispose() { }

    public static bool TryEvaluate(string expression, out double result)
    {
        result = 0;
        if (string.IsNullOrWhiteSpace(expression)) return false;

        string cleaned = expression.Trim().Replace(',', '.');
        try
        {
            var parser = new ExpressionParser(cleaned);
            double value = parser.ParseExpression();
            if (!parser.IsAtEnd || double.IsNaN(value) || double.IsInfinity(value))
            {
                return false;
            }
            result = value;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public static bool LooksLikeMathExpression(string input)
    {
        if (string.IsNullOrWhiteSpace(input) || input.Length < 3) return false;
        if (!MathCandidateRegex().IsMatch(input)) return false;
        // Must contain at least one operator or math function call
        return input.IndexOfAny(new[] { '+', '-', '*', '/', '%', '^', '(' }) >= 0;
    }

    [GeneratedRegex(@"^[\d\s\+\-\*/%\^\(\)\.,a-zA-Z]+$")]
    private static partial Regex MathCandidateRegex();

    private sealed class CalculatorSearchProvider : ISearchProvider
    {
        private readonly Func<ISystemLauncher?> _launcherFactory;

        public CalculatorSearchProvider(Func<ISystemLauncher?> launcherFactory)
        {
            _launcherFactory = launcherFactory;
        }

        public string ProviderId => "plugin.calculator";
        public string DisplayName => "Calculator";
        public int Priority => 100;

        public bool SupportsScope(SearchScope scope) =>
            scope is SearchScope.All or SearchScope.Calculator;

        public Task<IReadOnlyList<SearchItem>> SearchAsync(SearchQuery query, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(query.SearchText))
            {
                return Task.FromResult<IReadOnlyList<SearchItem>>(Array.Empty<SearchItem>());
            }

            if (query.Scope != SearchScope.Calculator && !LooksLikeMathExpression(query.SearchText))
            {
                return Task.FromResult<IReadOnlyList<SearchItem>>(Array.Empty<SearchItem>());
            }

            if (!TryEvaluate(query.SearchText, out double value))
            {
                return Task.FromResult<IReadOnlyList<SearchItem>>(Array.Empty<SearchItem>());
            }

            string formatted = Math.Abs(value - Math.Round(value)) < 1e-10
                ? Math.Round(value).ToString("0", CultureInfo.InvariantCulture)
                : Math.Round(value, 8).ToString("G15", CultureInfo.InvariantCulture);

            var item = new SearchItem
            {
                Id = $"calc:{formatted}",
                Title = $"= {formatted}",
                Subtitle = $"{query.SearchText} — Press Enter to copy result to clipboard",
                Category = SearchCategory.Calculator,
                CategoryLabel = "Calculator",
                Target = formatted,
                Glyph = "\uE8EF", // Calculator glyph in Segoe Fluent Icons
                ProviderId = ProviderId,
                CanPin = false,
                BasePriority = 200,
                Score = 1050,
                ExecuteAsync = async ct =>
                {
                    var launcher = _launcherFactory();
                    if (launcher is not null)
                    {
                        await launcher.CopyTextToClipboardAsync(formatted, ct).ConfigureAwait(false);
                    }
                    return ExecutionResult.Ok($"Copied {formatted} to clipboard", closeLauncher: true, copyToClipboardText: formatted);
                }
            };

            return Task.FromResult<IReadOnlyList<SearchItem>>(new[] { item });
        }
    }

    private sealed class ExpressionParser
    {
        private readonly string _text;
        private int _pos;

        public ExpressionParser(string text)
        {
            _text = text;
        }

        public bool IsAtEnd
        {
            get
            {
                SkipWhitespace();
                return _pos >= _text.Length;
            }
        }

        public double ParseExpression()
        {
            double left = ParseTerm();
            while (true)
            {
                SkipWhitespace();
                if (Match('+')) left += ParseTerm();
                else if (Match('-')) left -= ParseTerm();
                else break;
            }
            return left;
        }

        private double ParseTerm()
        {
            double left = ParsePower();
            while (true)
            {
                SkipWhitespace();
                if (Match('*')) left *= ParsePower();
                else if (Match('/'))
                {
                    double right = ParsePower();
                    if (Math.Abs(right) < 1e-15) throw new DivideByZeroException();
                    left /= right;
                }
                else if (Match('%'))
                {
                    double right = ParsePower();
                    if (Math.Abs(right) < 1e-15) throw new DivideByZeroException();
                    left %= right;
                }
                else break;
            }
            return left;
        }

        private double ParsePower()
        {
            double baseVal = ParseUnary();
            SkipWhitespace();
            if (Match('^'))
            {
                double exp = ParsePower();
                return Math.Pow(baseVal, exp);
            }
            return baseVal;
        }

        private double ParseUnary()
        {
            SkipWhitespace();
            if (Match('+')) return ParseUnary();
            if (Match('-')) return -ParseUnary();
            return ParsePrimary();
        }

        private double ParsePrimary()
        {
            SkipWhitespace();
            if (Match('('))
            {
                double inner = ParseExpression();
                SkipWhitespace();
                if (!Match(')')) throw new FormatException("Missing closing parenthesis");
                return inner;
            }

            if (_pos < _text.Length && char.IsLetter(_text[_pos]))
            {
                int start = _pos;
                while (_pos < _text.Length && char.IsLetter(_text[_pos])) _pos++;
                string ident = _text[start.._pos].ToLowerInvariant();
                SkipWhitespace();

                if (ident == "pi") return Math.PI;
                if (ident == "e") return Math.E;

                if (!Match('(')) throw new FormatException("Expected '(' after function");
                double arg = ParseExpression();
                SkipWhitespace();
                if (!Match(')')) throw new FormatException("Expected ')' after function argument");

                return ident switch
                {
                    "sqrt" => Math.Sqrt(arg),
                    "abs" => Math.Abs(arg),
                    "round" => Math.Round(arg),
                    "floor" => Math.Floor(arg),
                    "ceil" => Math.Ceiling(arg),
                    "sin" => Math.Sin(arg),
                    "cos" => Math.Cos(arg),
                    "tan" => Math.Tan(arg),
                    "log" => Math.Log10(arg),
                    "ln" => Math.Log(arg),
                    _ => throw new FormatException($"Unknown function '{ident}'")
                };
            }

            int numStart = _pos;
            bool hasDot = false;
            while (_pos < _text.Length && (char.IsDigit(_text[_pos]) || (_text[_pos] == '.' && !hasDot)))
            {
                if (_text[_pos] == '.') hasDot = true;
                _pos++;
            }

            if (_pos == numStart) throw new FormatException("Expected number");
            return double.Parse(_text[numStart.._pos], CultureInfo.InvariantCulture);
        }

        private void SkipWhitespace()
        {
            while (_pos < _text.Length && char.IsWhiteSpace(_text[_pos])) _pos++;
        }

        private bool Match(char expected)
        {
            if (_pos < _text.Length && _text[_pos] == expected)
            {
                _pos++;
                return true;
            }
            return false;
        }
    }
}
