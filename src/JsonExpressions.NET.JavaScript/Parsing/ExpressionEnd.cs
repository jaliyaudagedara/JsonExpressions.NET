using Acornima;

namespace JsonExpressions.NET.JavaScript.Parsing;

/// <summary>
/// Finds the <c>}}</c> that ends an expression, as JavaScript reads its texts, comments, regular expressions and
/// braces.
/// </summary>
internal static class ExpressionEnd
{
    private const string OpenBrace = "{";

    private const string OpenTemplateBrace = "${";

    private const string CloseBrace = "}";

    // A regular expression is only skipped here: the engine checks it when the expression runs.
    private static readonly TokenizerOptions _options = new()
    {
        OnRegExp = (in RegExpParsingContext _) => RegExpParseResult.ForSuccess(null, null),
    };

    /// <returns>The index of the <c>}}</c>, or -1 when there is none before the code ends or can't be read.</returns>
    public static int Find(string code)
    {
        Tokenizer tokenizer = new(code, 0, code.Length, SourceType.Script, sourceFile: null, _options);
        int depth = 0;
        int slashAfterRegex = -1;

        try
        {
            while (true)
            {
                Token token = tokenizer.GetToken();

                if (token.Kind == TokenKind.EOF)
                {
                    return -1;
                }

                if (token.Kind == TokenKind.RegExpLiteral)
                {
                    // JSON reads \b as a backspace, which nobody types there: the code is then read as it was typed.
                    if (code.AsSpan(token.Start..token.End).Contains('\b'))
                    {
                        return -1;
                    }

                    if (slashAfterRegex < 0)
                    {
                        slashAfterRegex = FindSlashOnSameLine(code, token.End);
                    }
                }

                if (token.Kind != TokenKind.Punctuator)
                {
                    continue;
                }

                switch (token.Value)
                {
                    case OpenBrace or OpenTemplateBrace:
                        depth++;
                        break;
                    case CloseBrace when depth == 0:
                        bool isEnd = code.AsSpan(token.End).StartsWith('}')
                            && (slashAfterRegex < 0
                                || slashAfterRegex > token.Start
                                || IsJavaScript(code[..token.Start]));

                        return isEnd ? token.Start : -1;
                    case CloseBrace:
                        depth--;
                        break;
                }
            }
        }
        catch (ParseErrorException)
        {
            return -1;
        }
    }

    private static int FindSlashOnSameLine(string code, int start)
    {
        ReadOnlySpan<char> rest = code.AsSpan(start);
        int index = rest.IndexOfAny("/\n\r\u2028\u2029");

        return index >= 0 && rest[index] == '/' ? start + index : -1;
    }

    // JSON reads \/ as /, which ends a regular expression too early, as in /api/v1/. Only a parser can tell that from
    // a division. The one of the engine never refuses code that runs.
    private static bool IsJavaScript(string code)
    {
        try
        {
            return SyntaxErrorFinder.FindErrorInFunctionBody(code) is null;
        }
        catch (InsufficientExecutionStackException)
        {
            // Nested too deep, which the engine reports.
            return true;
        }
    }
}
