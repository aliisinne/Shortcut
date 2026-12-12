using Shortcut.Core.Models;
using Shortcut.Core.Plugins;
using Shortcut.Core.Search;

namespace Shortcut.Tests;

public class QueryParserAndCalculatorTests
{
    [Theory]
    [InlineData("", SearchScope.All, "")]
    [InlineData("> lock", SearchScope.Commands, "lock")]
    [InlineData(">", SearchScope.Commands, "")]
    [InlineData("cb password", SearchScope.Clipboard, "password")]
    [InlineData("clip", SearchScope.Clipboard, "")]
    [InlineData("f report.pdf", SearchScope.Files, "report.pdf")]
    [InlineData("fav ", SearchScope.Favorites, "")]
    [InlineData("app chrome", SearchScope.Applications, "chrome")]
    [InlineData("= 24 * 7", SearchScope.Calculator, "24 * 7")]
    [InlineData("notepad", SearchScope.All, "notepad")]
    public void QueryParser_ExtractsScopeAndSearchText(string input, SearchScope expectedScope, string expectedText)
    {
        var parsed = QueryParser.Parse(input);
        Assert.Equal(expectedScope, parsed.Scope);
        Assert.Equal(expectedText, parsed.SearchText);
    }

    [Theory]
    [InlineData("2 + 3 * 4", 14)]
    [InlineData("(2 + 3) * 4", 20)]
    [InlineData("100 / 4 - 5", 20)]
    [InlineData("2 ^ 10", 1024)]
    [InlineData("sqrt(144) + abs(-8)", 20)]
    [InlineData("12,5 * 2", 25)]
    [InlineData("-15 + 40", 25)]
    public void CalculatorPlugin_EvaluatesExpressionsAccurately(string expr, double expected)
    {
        Assert.True(CalculatorPlugin.TryEvaluate(expr, out double actual));
        Assert.Equal(expected, actual, precision: 6);
    }

    [Theory]
    [InlineData("10 / 0")]
    [InlineData("not a formula")]
    [InlineData("(2 + 3")]
    [InlineData("")]
    public void CalculatorPlugin_RejectsInvalidOrDivideByZero(string expr)
    {
        Assert.False(CalculatorPlugin.TryEvaluate(expr, out _));
    }
}
