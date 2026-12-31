namespace JsonExpressions.NET;

/// <summary>
/// Finds the <c>}}</c> that ends an expression.
/// </summary>
internal static class ExpressionEnd
{
    private const int FirstCopyLength = 256;

    private const int CopyGrowth = 4;

    /// <summary>
    /// Asks the language for the end of the expression that starts at <paramref name="start"/>.
    /// </summary>
    /// <returns>The index of the <c>}}</c> in <paramref name="text"/>, or -1.</returns>
    /// <exception cref="InvalidOperationException">The language gave an index that is not a <c>}}</c>.</exception>
    public static int Find(IExpressionLanguage language, string text, int start)
    {
        // The language gets a short copy first: a lexer can cost as much as all the text that comes after the marker.
        int length = FirstCopyLength;

        while (true)
        {
            bool isWholeText = length >= text.Length - start;
            string code = isWholeText ? text[start..] : text.Substring(start, length);
            int end = language.FindExpressionEnd(code);

            if (end != -1)
            {
                return start + Check(end, code, language);
            }

            if (isWholeText)
            {
                return -1;
            }

            length *= CopyGrowth;
        }
    }

    /// <summary>
    /// Finds the end of the expression that starts at index 0, by its quotes and braces.
    /// </summary>
    /// <returns>The index of the <c>}}</c>, or -1.</returns>
    public static int FindDefault(ReadOnlySpan<char> code)
    {
        int depth = 0;
        int index = 0;

        while (index < code.Length)
        {
            switch (code[index])
            {
                case '\'' or '"' or '`':
                    index = FindClosingQuote(code, index);
                    break;
                case '{':
                    depth++;
                    break;
                case '}' when depth == 0 && code[index..].StartsWith(StringValueParser.MarkerEnd):
                    return index;
                case '}':
                    depth--;
                    break;
            }

            index++;
        }

        return -1;
    }

    private static int FindClosingQuote(ReadOnlySpan<char> code, int openingQuote)
    {
        int index = openingQuote + 1;

        while (index < code.Length && code[index] != code[openingQuote])
        {
            index += code[index] == '\\' ? 2 : 1;
        }

        return index;
    }

    private static int Check(int end, string code, IExpressionLanguage language)
    {
        if (end < 0
            || end > code.Length
            || !code.AsSpan(end).StartsWith(StringValueParser.MarkerEnd, StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                $"The '{language.Name}' language's {nameof(IExpressionLanguage.FindExpressionEnd)} returned {end}, "
                + $"which is not the index of a '{StringValueParser.MarkerEnd}' in the code.");
        }

        return end;
    }
}
