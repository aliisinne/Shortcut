using Shortcut.Core.Search;

namespace Shortcut.Tests;

public class FuzzyMatcherTests
{
    [Fact]
    public void ExactMatch_ReturnsHighestScoreAndFullIndices()
    {
        var result = FuzzyMatcher.Match("Notepad", "Notepad");
        Assert.True(result.IsMatch);
        Assert.Equal(1000, result.Score);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6 }, result.MatchedIndices);
    }

    [Fact]
    public void PrefixMatch_BeatsMidStringSubstring()
    {
        var prefix = FuzzyMatcher.Match("note", "Notepad");
        var mid = FuzzyMatcher.Match("note", "OneNote");

        Assert.True(prefix.IsMatch);
        Assert.True(mid.IsMatch);
        Assert.True(prefix.Score > mid.Score);
    }

    [Theory]
    [InlineData("vsc", "Visual Studio Code")]
    [InlineData("tm", "Task Manager")]
    [InlineData("cp", "Control Panel")]
    public void AcronymSubsequence_MatchesCleanly(string query, string target)
    {
        var result = FuzzyMatcher.Match(query, target);
        Assert.True(result.IsMatch);
        Assert.Equal(query.Length, result.MatchedIndices.Count);
    }

    [Theory]
    [InlineData("notepda", "Notepad")]
    [InlineData("chorme", "Chrome")]
    [InlineData("calclator", "Calculator")]
    [InlineData("setings", "Settings")]
    public void TypoTolerance_MatchesTranspositionsAndOmissions(string query, string target)
    {
        var result = FuzzyMatcher.Match(query, target, allowTypos: true);
        Assert.True(result.IsMatch);
        Assert.True(result.Score >= 180);
    }

    [Fact]
    public void TypoToleranceDisabled_RejectsMisspelledQuery()
    {
        var result = FuzzyMatcher.Match("notepda", "Notepad", allowTypos: false);
        Assert.False(result.IsMatch);
    }

    [Theory]
    [InlineData("gorev yoneticisi", "Görev Yöneticisi")]
    [InlineData("ses ayarlari", "Ses Ayarları")]
    [InlineData("geri donusum", "Geri Dönüşüm Kutusu")]
    [InlineData("ISTANBUL", "istanbul")]
    public void TurkishDiacriticNormalization_MatchesWithAlignedLength(string query, string target)
    {
        var result = FuzzyMatcher.Match(query, target);
        Assert.True(result.IsMatch);
        Assert.Equal(target.Length, FuzzyMatcher.Normalize(target).Length);
    }

    [Fact]
    public void UnrelatedStrings_DoNotMatch()
    {
        var result = FuzzyMatcher.Match("zzzzqqq", "Visual Studio Code");
        Assert.False(result.IsMatch);
    }
}
