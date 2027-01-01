using Acornima;

namespace JsonExpressions.NET.JavaScript.Parsing;

/// <summary>
/// Finds the syntax error in a text. The language parses a text inside code of its own, so its error can be in the
/// wrong place.
/// </summary>
internal static class SyntaxErrorFinder
{
    // Allows what an engine can allow, so that the error is not about syntax that the engine has.
    private static readonly ParserOptions _parserOptions = new()
    {
        ExperimentalESFeatures = ExperimentalESFeatures.All,
        AllowReturnOutsideFunction = true,
    };

    /// <summary>
    /// Finds the error of a function, or <see langword="null"/> when there is none.
    /// </summary>
    public static ParseErrorException? FindErrorInExpression(string text, bool isStrict)
    {
        return FindError(parser => parser.ParseExpression(text, strict: isStrict));
    }

    /// <summary>
    /// Finds the error of a library or of an expression with statements, or <see langword="null"/> when there is none.
    /// </summary>
    public static ParseErrorException? FindErrorInFunctionBody(string text)
    {
        return FindError(parser => parser.ParseScript(text));
    }

    private static ParseErrorException? FindError(Action<Parser> parse)
    {
        try
        {
            parse(new Parser(_parserOptions));

            return null;
        }
        catch (ParseErrorException error)
        {
            return error;
        }
    }
}
