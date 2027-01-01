namespace JsonExpressions.NET;

/// <summary>
/// Finds the <c>}}</c> that ends an expression.
/// </summary>
internal static class MarkerEndFinder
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
        foreach (string code in GetCopies(text, start))
        {
            int end = FindInCopy(language, code);

            if (end >= 0)
            {
                return start + end;
            }
        }

        return -1;
    }

    /// <summary>
    /// Gives the text from <paramref name="start"/> on in longer and longer copies: a lexer can cost as much as all the
    /// text that comes after the marker.
    /// </summary>
    public static IEnumerable<string> GetCopies(string text, int start)
    {
        int length = FirstCopyLength;

        while (length < text.Length - start)
        {
            yield return text.Substring(start, length);

            length *= CopyGrowth;
        }

        yield return text[start..];
    }

    /// <summary>
    /// Asks the language for the end of the expression that starts at index 0.
    /// </summary>
    /// <returns>The index of the <c>}}</c>, or -1.</returns>
    /// <exception cref="InvalidOperationException">The language gave an index that is not a <c>}}</c>.</exception>
    public static int FindInCopy(IExpressionLanguage language, string code)
    {
        int end = language.FindExpressionEnd(code);

        return end == -1 ? -1 : Check(end, code, language);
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
