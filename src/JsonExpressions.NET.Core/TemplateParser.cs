namespace JsonExpressions.NET;

/// <summary>
/// Splits a string value into literal text and <c>${{ expr }}</c> expressions.
/// </summary>
internal static class TemplateParser
{
    public const string MarkerStart = "${{";

    private const string MarkerEnd = "}}";

    /// <summary>
    /// Parses <paramref name="value"/>. An empty list means an empty string, and a value with no expression
    /// segment is a literal.
    /// </summary>
    /// <exception cref="FormatException">A marker is not closed, or its expression is empty.</exception>
    public static IReadOnlyList<TemplateSegment> Parse(string value)
    {
        List<TemplateSegment> segments = [];
        int position = 0;

        while (position < value.Length)
        {
            int markerStart = value.IndexOf(MarkerStart, position, StringComparison.Ordinal);

            if (markerStart < 0)
            {
                segments.Add(new TemplateSegment(value[position..], IsExpression: false));
                break;
            }

            if (markerStart > position)
            {
                segments.Add(new TemplateSegment(value[position..markerStart], IsExpression: false));
            }

            int expressionStart = markerStart + MarkerStart.Length;
            int markerEnd = FindMarkerEnd(value, expressionStart, markerStart);
            string expression = value[expressionStart..markerEnd].Trim();

            if (expression.Length == 0)
            {
                throw new FormatException($"The '{MarkerStart}' marker at index {markerStart} has no expression.");
            }

            segments.Add(new TemplateSegment(expression, IsExpression: true));
            position = markerEnd + MarkerEnd.Length;
        }

        return segments;
    }

    /// <summary>
    /// Returns the index of the <c>}}</c> that closes the marker: the first one reached at brace depth zero,
    /// ignoring braces inside quoted strings.
    /// </summary>
    private static int FindMarkerEnd(string value, int expressionStart, int markerStart)
    {
        int depth = 0;
        char? quote = null;

        for (int index = expressionStart; index < value.Length; index++)
        {
            char character = value[index];

            if (quote is not null)
            {
                if (character == '\\')
                {
                    index++;
                }
                else if (character == quote)
                {
                    quote = null;
                }
            }
            else if (character is '\'' or '"' or '`')
            {
                quote = character;
            }
            else if (character == '{')
            {
                depth++;
            }
            else if (character == '}')
            {
                if (depth == 0 && value.AsSpan(index).StartsWith(MarkerEnd, StringComparison.Ordinal))
                {
                    return index;
                }

                depth--;
            }
        }

        throw new FormatException(
            $"The '{MarkerStart}' marker at index {markerStart} is not closed with '{MarkerEnd}'.");
    }
}
