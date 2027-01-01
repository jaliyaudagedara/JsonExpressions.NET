namespace JsonExpressions.NET;

/// <summary>
/// Splits a string value into literal text and <c>${{ expr }}</c> expressions.
/// </summary>
internal static class StringValueParser
{
    public const string MarkerStart = "${{";

    public const string MarkerEnd = "}}";

    /// <summary>
    /// Splits a value. When the language finds no end for a marker, quotes and braces are counted, for that marker and
    /// those after it, so that the language itself reports code that it cannot read.
    /// </summary>
    /// <exception cref="InvalidMarkerException">A marker is not closed, or its expression is empty.</exception>
    public static IReadOnlyList<StringValueSegment> Parse(string value, IExpressionLanguage language)
    {
        (IReadOnlyList<StringValueSegment> segments, int openMarkerStart) =
            Split(value, language, countsQuotesAfterMiss: true);

        if (openMarkerStart >= 0)
        {
            throw new InvalidMarkerException(
                $"The '{MarkerStart}' marker at index {openMarkerStart} has no '{MarkerEnd}' that ends it. Check its code "
                + $"for a brace or quote that is not closed: a '{MarkerEnd}' inside {{ }}, in a text or in a comment does "
                + "not count.");
        }

        return segments;
    }

    /// <summary>
    /// Splits a value as the language reads it.
    /// </summary>
    /// <returns><see langword="null"/> when the language finds no end for a marker.</returns>
    /// <exception cref="InvalidMarkerException">An expression is empty.</exception>
    public static IReadOnlyList<StringValueSegment>? ParseAsLanguageReads(string value, IExpressionLanguage language)
    {
        (IReadOnlyList<StringValueSegment> segments, int openMarkerStart) =
            Split(value, language, countsQuotesAfterMiss: false);

        return openMarkerStart < 0 ? segments : null;
    }

    // Stops at the first marker without an end, and gives its index, or -1 when every marker has one.
    private static (IReadOnlyList<StringValueSegment> Segments, int OpenMarkerStart) Split(
        string value,
        IExpressionLanguage language,
        bool countsQuotesAfterMiss)
    {
        List<StringValueSegment> segments = [];
        bool countsQuotes = false;
        int position = 0;

        while (position < value.Length)
        {
            int markerStart = value.IndexOf(MarkerStart, position, StringComparison.Ordinal);

            if (markerStart < 0)
            {
                segments.Add(new StringValueSegment(value[position..], IsExpression: false));
                break;
            }

            if (markerStart > position)
            {
                segments.Add(new StringValueSegment(value[position..markerStart], IsExpression: false));
            }

            int expressionStart = markerStart + MarkerStart.Length;
            int markerEnd = countsQuotes ? -1 : MarkerEndFinder.Find(language, value, expressionStart);

            if (markerEnd < 0 && countsQuotesAfterMiss)
            {
                // Asking the language again for each later marker could cost the length of the value each time.
                countsQuotes = true;
                int end = MarkerEndFinder.FindDefault(value.AsSpan(expressionStart));
                markerEnd = end < 0 ? -1 : expressionStart + end;
            }

            if (markerEnd < 0)
            {
                return (segments, markerStart);
            }

            segments.Add(ReadExpression(value, markerStart, markerEnd));
            position = markerEnd + MarkerEnd.Length;
        }

        return (segments, OpenMarkerStart: -1);
    }

    private static StringValueSegment ReadExpression(string value, int markerStart, int markerEnd)
    {
        string expression = value[(markerStart + MarkerStart.Length)..markerEnd].Trim();

        if (expression.Length == 0)
        {
            throw new InvalidMarkerException($"The '{MarkerStart}' marker at index {markerStart} has no expression.");
        }

        return new StringValueSegment(expression, IsExpression: true);
    }
}
