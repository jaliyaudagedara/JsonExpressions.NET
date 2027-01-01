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

    private const string LineBreaks = "\n\r\u2028\u2029";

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
        int otherRegexEnd = -1;
        int regexEnd = -1;

        try
        {
            while (true)
            {
                Token token = tokenizer.GetToken();

                if (regexEnd >= 0 && IsCutRegex(code, regexEnd, token))
                {
                    return -1;
                }

                regexEnd = token.Kind == TokenKind.RegExpLiteral ? token.End : -1;

                switch (token.Kind)
                {
                    case TokenKind.EOF:
                        return -1;

                    // JSON reads \b as a backspace, which nobody types there: the code is then read as it is written.
                    case TokenKind.RegExpLiteral when code.AsSpan(token.Start..token.End).Contains('\b'):
                        return -1;
                    case TokenKind.RegExpLiteral when otherRegexEnd < 0:
                        otherRegexEnd = FindOtherRegexEnd(code, token);
                        break;
                    case TokenKind.Punctuator when token.Value is OpenBrace or OpenTemplateBrace:
                        depth++;
                        break;
                    case TokenKind.Punctuator when token.Value is CloseBrace && depth == 0:
                        return IsEnd(code, token, otherRegexEnd) ? token.Start : -1;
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

    // JSON reads \/ as /, so /<\/i>/ becomes /</i>/. On the same line, hardly anything but these follows a regular
    // expression that is complete.
    private static bool IsCutRegex(string code, int regexEnd, Token next)
    {
        return code.AsSpan(0, code.LastIndexOf('/', regexEnd - 1)).EndsWith('<')
            && !code.AsSpan(regexEnd..next.Start).ContainsAny(LineBreaks)
            && next.Kind != TokenKind.EOF
            && next.Value is not ("." or ")" or "," or ";" or ":" or "]" or "||" or CloseBrace);
    }

    private static bool IsEnd(string code, Token closeBrace, int otherRegexEnd)
    {
        return code.AsSpan(closeBrace.End).StartsWith('}')
            && (otherRegexEnd < 0
                || otherRegexEnd > closeBrace.Start
                || IsJavaScript(code[..closeBrace.Start]));
    }

    // Where the regular expression also can end: at a slash that is escaped in it, or at the next one on its line.
    private static int FindOtherRegexEnd(string code, Token regex)
    {
        if (code.AsSpan(regex.Start..regex.End).Contains("\\/", StringComparison.Ordinal))
        {
            return regex.Start;
        }

        int start = regex.End;
        ReadOnlySpan<char> rest = code.AsSpan(start);
        int index = rest.IndexOfAny("/" + LineBreaks);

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
