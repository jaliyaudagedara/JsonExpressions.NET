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
    private static readonly TokenizerOptions _tokenizerOptions = new()
    {
        OnRegExp = (in RegExpParsingContext _) => RegExpParseResult.ForSuccess(null, null),
    };

    /// <returns>The index of the <c>}}</c>, or -1 when there is none before the code ends or can't be read.</returns>
    public static int Find(string code)
    {
        Tokenizer tokenizer = new(code, 0, code.Length, SourceType.Script, sourceFile: null, _tokenizerOptions);
        int depth = 0;
        int slashAfterRegex = -1;

        try
        {
            while (true)
            {
                Token token = tokenizer.GetToken();

                switch (token.Kind)
                {
                    case TokenKind.EOF:
                        return -1;

                    // JSON reads \b as a backspace, which nobody types there: the code is then read as it is written.
                    case TokenKind.RegExpLiteral when code.AsSpan(token.Start..token.End).Contains('\b'):
                        return -1;
                    case TokenKind.RegExpLiteral when slashAfterRegex < 0:
                        slashAfterRegex = FindSlashOnSameLine(code, token.End);
                        break;
                    case TokenKind.Punctuator when token.Value is OpenBrace or OpenTemplateBrace:
                        depth++;
                        break;
                    case TokenKind.Punctuator when token.Value is CloseBrace && depth == 0:
                        return IsEnd(code, token, slashAfterRegex) ? token.Start : -1;
                    case TokenKind.Punctuator when token.Value is CloseBrace:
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

    private static bool IsEnd(string code, Token closeBrace, int slashAfterRegex)
    {
        return code.AsSpan(closeBrace.End).StartsWith('}')
            && (slashAfterRegex < 0
                || slashAfterRegex > closeBrace.Start
                || IsJavaScript(code[..closeBrace.Start]));
    }

    private static int FindSlashOnSameLine(string code, int start)
    {
        ReadOnlySpan<char> rest = code.AsSpan(start);
        int index = rest.IndexOfAny("/\n\r\u2028\u2029");

        return index >= 0 && rest[index] == '/' ? start + index : -1;
    }

    // JSON reads \\ as \, so /\\/ becomes /\/ and goes on up to the next slash, as in /\/.test(path) ? a / b / c : 0.
    // Only a parser can tell that from a division. The one of the engine never refuses code that runs.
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
