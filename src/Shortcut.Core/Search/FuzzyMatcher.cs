using System.Globalization;
using System.Text;

namespace Shortcut.Core.Search;

public readonly record struct FuzzyMatchResult(bool IsMatch, double Score, IReadOnlyList<int> MatchedIndices)
{
    public static FuzzyMatchResult NoMatch => new(false, 0, Array.Empty<int>());
}

public static class FuzzyMatcher
{
    public static FuzzyMatchResult Match(string query, string target, bool allowTypos = true)
    {
        if (string.IsNullOrWhiteSpace(query) || string.IsNullOrWhiteSpace(target))
        {
            return FuzzyMatchResult.NoMatch;
        }

        string normQuery = Normalize(query.Trim());
        string normTarget = Normalize(target);

        if (normQuery.Length == 0 || normTarget.Length == 0)
        {
            return FuzzyMatchResult.NoMatch;
        }

        // 1. Exact match
        if (string.Equals(normQuery, normTarget, StringComparison.Ordinal))
        {
            return new FuzzyMatchResult(true, 1000, CreateRange(0, target.Length));
        }

        // 2. Prefix match
        if (normTarget.StartsWith(normQuery, StringComparison.Ordinal))
        {
            double lengthRatio = (double)normQuery.Length / normTarget.Length;
            double score = 860 + (lengthRatio * 100);
            return new FuzzyMatchResult(true, score, CreateRange(0, Math.Min(normQuery.Length, target.Length)));
        }

        // 3. Contiguous substring match
        int subIndex = normTarget.IndexOf(normQuery, StringComparison.Ordinal);
        if (subIndex >= 0)
        {
            bool atWordBoundary = subIndex == 0 || IsWordSeparator(normTarget[subIndex - 1]);
            double lengthRatio = (double)normQuery.Length / normTarget.Length;
            double score = (atWordBoundary ? 760 : 620) + (lengthRatio * 80) - Math.Min(subIndex * 2.5, 40);
            return new FuzzyMatchResult(true, score, CreateRange(subIndex, Math.Min(normQuery.Length, target.Length - subIndex)));
        }

        // 4. Multi-token query match (all tokens match somewhere)
        string[] queryTokens = normQuery.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (queryTokens.Length > 1)
        {
            var tokenResult = MatchMultiToken(queryTokens, normTarget, allowTypos);
            if (tokenResult.IsMatch)
            {
                return tokenResult;
            }
        }

        // 5. Ordered subsequence / acronym match (e.g. "vsc" -> "Visual Studio Code", "tm" -> "Task Manager")
        var subseq = MatchSubsequence(normQuery, normTarget);
        if (subseq.IsMatch)
        {
            return subseq;
        }

        // 6. Typo-tolerant Damerau-Levenshtein match against full target or individual words
        if (allowTypos && normQuery.Length >= 3)
        {
            var typoResult = MatchWithTypoTolerance(normQuery, normTarget);
            if (typoResult.IsMatch)
            {
                return typoResult;
            }
        }

        return FuzzyMatchResult.NoMatch;
    }

    public static FuzzyMatchResult MatchAcrossFields(
        string query,
        string title,
        string? subtitle,
        IReadOnlyList<string>? keywords,
        bool allowTypos = true)
    {
        var titleMatch = Match(query, title, allowTypos);
        double bestScore = titleMatch.IsMatch ? titleMatch.Score : 0;
        IReadOnlyList<int> titleIndices = titleMatch.IsMatch ? titleMatch.MatchedIndices : Array.Empty<int>();
        bool anyMatch = titleMatch.IsMatch;

        if (keywords is not null && keywords.Count > 0)
        {
            for (int i = 0; i < keywords.Count; i++)
            {
                var kwMatch = Match(query, keywords[i], allowTypos);
                if (kwMatch.IsMatch)
                {
                    double weighted = kwMatch.Score * 0.88;
                    if (weighted > bestScore)
                    {
                        bestScore = weighted;
                        anyMatch = true;
                    }
                }
            }
        }

        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            // Subtitle match has lower weight than title and keyword matches, and stricter typo rules
            var subMatch = Match(query, subtitle, allowTypos: false);
            if (subMatch.IsMatch)
            {
                double weighted = subMatch.Score * 0.52;
                if (weighted > bestScore)
                {
                    bestScore = weighted;
                    anyMatch = true;
                }
            }
        }

        return anyMatch
            ? new FuzzyMatchResult(true, bestScore, titleIndices)
            : FuzzyMatchResult.NoMatch;
    }

    private static FuzzyMatchResult MatchMultiToken(string[] tokens, string normTarget, bool allowTypos)
    {
        var indices = new List<int>();
        double totalScore = 0;

        foreach (string token in tokens)
        {
            var tokenMatch = Match(token, normTarget, allowTypos);
            if (!tokenMatch.IsMatch)
            {
                return FuzzyMatchResult.NoMatch;
            }

            totalScore += tokenMatch.Score;
            indices.AddRange(tokenMatch.MatchedIndices);
        }

        double avgScore = (totalScore / tokens.Length) * 0.92;
        indices.Sort();
        var deduped = indices.Distinct().ToArray();
        return new FuzzyMatchResult(true, avgScore, deduped);
    }

    private static FuzzyMatchResult MatchSubsequence(string query, string target)
    {
        if (query.Length > target.Length)
        {
            return FuzzyMatchResult.NoMatch;
        }

        // Greedy word-boundary-preferring subsequence match
        var matched = new int[query.Length];
        int qi = 0;
        int ti = 0;

        while (qi < query.Length && ti < target.Length)
        {
            char qc = query[qi];
            if (qc == ' ')
            {
                qi++;
                continue;
            }

            // Look ahead for a word-boundary match if available within a reasonable span
            int foundIdx = -1;
            int firstIdx = -1;
            for (int scan = ti; scan < target.Length; scan++)
            {
                if (target[scan] == qc)
                {
                    if (firstIdx < 0) firstIdx = scan;
                    if (scan == 0 || IsWordSeparator(target[scan - 1]))
                    {
                        foundIdx = scan;
                        break;
                    }
                    // If immediate consecutive continuation of previous matched char, prefer it strongly
                    if (qi > 0 && scan == matched[qi - 1] + 1)
                    {
                        foundIdx = scan;
                        break;
                    }
                }
            }

            int pick = foundIdx >= 0 ? foundIdx : firstIdx;
            if (pick < 0)
            {
                return FuzzyMatchResult.NoMatch;
            }

            matched[qi] = pick;
            ti = pick + 1;
            qi++;
        }

        if (qi < query.Length)
        {
            return FuzzyMatchResult.NoMatch;
        }

        int consecutiveBonus = 0;
        int boundaryHits = 0;
        int totalGap = 0;

        for (int i = 0; i < matched.Length; i++)
        {
            int pos = matched[i];
            if (pos == 0 || IsWordSeparator(target[pos - 1]))
            {
                boundaryHits++;
            }

            if (i > 0)
            {
                int gap = pos - matched[i - 1] - 1;
                if (gap == 0)
                {
                    consecutiveBonus++;
                }
                else
                {
                    totalGap += gap;
                }
            }
        }

        // Avoid noisy scattered single-character matches across very long paths
        if (query.Length >= 3 && boundaryHits == 0 && consecutiveBonus == 0 && totalGap > query.Length * 3)
        {
            return FuzzyMatchResult.NoMatch;
        }

        double score = 380
            + (boundaryHits * 65)
            + (consecutiveBonus * 35)
            - (totalGap * 6.5)
            - (matched[0] * 2.0)
            + ((double)query.Length / target.Length * 60);

        if (score < 160)
        {
            return FuzzyMatchResult.NoMatch;
        }

        return new FuzzyMatchResult(true, Math.Min(score, 840), matched);
    }

    private static FuzzyMatchResult MatchWithTypoTolerance(string query, string target)
    {
        int maxAllowedDist = query.Length switch
        {
            <= 3 => 1,
            <= 6 => 1,
            _ => 2
        };

        // Check whole target (or prefix window of target)
        int compareLen = Math.Min(target.Length, query.Length + maxAllowedDist);
        string targetPrefix = target[..compareLen];
        int prefixDist = DamerauLevenshteinDistance(query, targetPrefix, maxAllowedDist);
        if (prefixDist <= maxAllowedDist)
        {
            double score = 460 - (prefixDist * 110) + ((double)query.Length / Math.Max(target.Length, 1) * 40);
            return new FuzzyMatchResult(true, Math.Max(score, 200), CreateRange(0, Math.Min(query.Length, target.Length)));
        }

        // Check individual words in target
        int wordStart = 0;
        int bestDist = int.MaxValue;
        int bestWordStart = -1;
        int bestWordLen = 0;

        for (int i = 0; i <= target.Length; i++)
        {
            if (i == target.Length || IsWordSeparator(target[i]))
            {
                int wordLen = i - wordStart;
                if (wordLen >= 3)
                {
                    string word = target.Substring(wordStart, wordLen);
                    string slice = word.Length > query.Length + maxAllowedDist
                        ? word[..(query.Length + maxAllowedDist)]
                        : word;

                    int dist = DamerauLevenshteinDistance(query, slice, maxAllowedDist);
                    if (dist <= maxAllowedDist && dist < bestDist)
                    {
                        bestDist = dist;
                        bestWordStart = wordStart;
                        bestWordLen = Math.Min(query.Length, wordLen);
                    }
                }
                wordStart = i + 1;
            }
        }

        if (bestDist <= maxAllowedDist && bestWordStart >= 0)
        {
            double score = 400 - (bestDist * 105) - Math.Min(bestWordStart * 1.5, 30);
            return new FuzzyMatchResult(true, Math.Max(score, 180), CreateRange(bestWordStart, bestWordLen));
        }

        return FuzzyMatchResult.NoMatch;
    }

    public static int DamerauLevenshteinDistance(string source, string target, int maxDistance = int.MaxValue)
    {
        int n = source.Length;
        int m = target.Length;

        if (Math.Abs(n - m) > maxDistance)
        {
            return maxDistance + 1;
        }

        if (n == 0) return m;
        if (m == 0) return n;

        int[,] d = new int[n + 1, m + 1];
        for (int i = 0; i <= n; i++) d[i, 0] = i;
        for (int j = 0; j <= m; j++) d[0, j] = j;

        for (int i = 1; i <= n; i++)
        {
            int rowMin = int.MaxValue;
            for (int j = 1; j <= m; j++)
            {
                int cost = source[i - 1] == target[j - 1] ? 0 : 1;
                int val = Math.Min(
                    Math.Min(d[i - 1, j] + 1, d[i, j - 1] + 1),
                    d[i - 1, j - 1] + cost);

                if (i > 1 && j > 1 && source[i - 1] == target[j - 2] && source[i - 2] == target[j - 1])
                {
                    val = Math.Min(val, d[i - 2, j - 2] + 1);
                }

                d[i, j] = val;
                if (val < rowMin) rowMin = val;
            }

            if (rowMin > maxDistance)
            {
                return maxDistance + 1;
            }
        }

        return d[n, m];
    }

    /// <summary>
    /// Normalizes strings with 1:1 character length preservation so matched indices align directly with original text.
    /// Handles Turkish and Latin diacritics (İ/ı/ğ/ş/ç/ö/ü etc.).
    /// </summary>
    public static string Normalize(string input)
    {
        if (string.IsNullOrEmpty(input)) return string.Empty;

        Span<char> buffer = input.Length <= 256 ? stackalloc char[input.Length] : new char[input.Length];
        for (int i = 0; i < input.Length; i++)
        {
            buffer[i] = NormalizeChar(input[i]);
        }

        return new string(buffer);
    }

    private static char NormalizeChar(char c)
    {
        return c switch
        {
            'İ' or 'I' or 'ı' or 'î' or 'ï' or 'í' or 'ì' or 'Î' or 'Ï' or 'Í' or 'Ì' => 'i',
            'Ğ' or 'ğ' => 'g',
            'Ş' or 'ş' => 's',
            'Ç' or 'ç' => 'c',
            'Ö' or 'ö' or 'Ó' or 'ó' or 'Ò' or 'ò' or 'Ô' or 'ô' => 'o',
            'Ü' or 'ü' or 'Ú' or 'ú' or 'Ù' or 'ù' or 'Û' or 'û' => 'u',
            'Á' or 'á' or 'À' or 'à' or 'Â' or 'â' or 'Ä' or 'ä' => 'a',
            'É' or 'é' or 'È' or 'è' or 'Ê' or 'ê' or 'Ë' or 'ë' => 'e',
            'Ñ' or 'ñ' => 'n',
            _ => char.ToLowerInvariant(c)
        };
    }

    private static bool IsWordSeparator(char c) =>
        c == ' ' || c == '-' || c == '_' || c == '.' || c == '\\' || c == '/' || c == '(' || c == ')';

    private static int[] CreateRange(int start, int length)
    {
        if (length <= 0) return Array.Empty<int>();
        var result = new int[length];
        for (int i = 0; i < length; i++)
        {
            result[i] = start + i;
        }
        return result;
    }
}
