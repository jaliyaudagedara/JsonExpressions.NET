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
        for (int length = FirstCopyLength; ; length *= CopyGrowth)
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
        }
    }

    /// <summary>
    /// Finds the end of the expression that starts at index 0, by its quotes and braces.
    /// </summary>
    /// <returns>The index of the <c>}}</c>, or -1.</returns>
    public static int FindDefault(ReadOnlySpan<char> code)
    {
        int depth = 0;
        char? quote = null;
        bool isEscaped = false;
        bool isClosing = false;

        for (int index = 0; index < code.Length; index++)
        {
            char character = code[index];

            if (isEscaped)
            {
                isEscaped = false;
                continue;
            }

            if (quote is not null)
            {
                if (character == '\\')
                {
                    isEscaped = true;
                }
                else if (character == quote)
                {
                    quote = null;
                }

                continue;
            }

            if (isClosing)
            {
                if (character == '}')
                {
                    return index - 1;
                }

                // The brace before this character closed one that the expression never opened.
                isClosing = false;
                depth--;
            }

            if (character is '\'' or '"' or '`')
            {
                quote = character;
            }
            else if (character == '{')
            {
                depth++;
            }
            else if (character == '}')
            {
                if (depth == 0)
                {
                    isClosing = true;
                }
                else
                {
                    depth--;
                }
            }
        }

        return -1;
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
