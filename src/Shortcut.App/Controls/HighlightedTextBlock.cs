using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;

namespace Shortcut.App.Controls;

public sealed class HighlightedTextBlock : TextBlock
{
    public static readonly DependencyProperty SourceTextProperty = DependencyProperty.Register(
        nameof(SourceText),
        typeof(string),
        typeof(HighlightedTextBlock),
        new PropertyMetadata(string.Empty, OnHighlightChanged));

    public static readonly DependencyProperty HighlightIndicesProperty = DependencyProperty.Register(
        nameof(HighlightIndices),
        typeof(IReadOnlyList<int>),
        typeof(HighlightedTextBlock),
        new PropertyMetadata(null, OnHighlightChanged));

    public static readonly DependencyProperty HighlightBrushProperty = DependencyProperty.Register(
        nameof(HighlightBrush),
        typeof(System.Windows.Media.Brush),
        typeof(HighlightedTextBlock),
        new PropertyMetadata(null, OnHighlightChanged));

    public string SourceText
    {
        get => (string)GetValue(SourceTextProperty);
        set => SetValue(SourceTextProperty, value);
    }

    public IReadOnlyList<int>? HighlightIndices
    {
        get => (IReadOnlyList<int>?)GetValue(HighlightIndicesProperty);
        set => SetValue(HighlightIndicesProperty, value);
    }

    public System.Windows.Media.Brush? HighlightBrush
    {
        get => (System.Windows.Media.Brush?)GetValue(HighlightBrushProperty);
        set => SetValue(HighlightBrushProperty, value);
    }

    private static void OnHighlightChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is HighlightedTextBlock tb)
        {
            tb.RebuildInlines();
        }
    }

    private void RebuildInlines()
    {
        Inlines.Clear();
        string text = SourceText ?? string.Empty;
        if (text.Length == 0) return;

        var indices = HighlightIndices;
        if (indices is null || indices.Count == 0)
        {
            Inlines.Add(new Run(text));
            return;
        }

        var highlightedSet = new HashSet<int>(indices);
        int runStart = 0;
        bool inHighlight = highlightedSet.Contains(0);

        for (int i = 1; i <= text.Length; i++)
        {
            bool curHighlight = i < text.Length && highlightedSet.Contains(i);
            if (i == text.Length || curHighlight != inHighlight)
            {
                string segment = text.Substring(runStart, i - runStart);
                var run = new Run(segment);
                if (inHighlight)
                {
                    run.FontWeight = FontWeights.SemiBold;
                    if (HighlightBrush is not null)
                    {
                        run.Foreground = HighlightBrush;
                    }
                }
                Inlines.Add(run);
                runStart = i;
                inHighlight = curHighlight;
            }
        }
    }
}
