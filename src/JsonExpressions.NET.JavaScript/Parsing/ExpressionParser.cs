using Acornima.Ast;
using Jint;

namespace JsonExpressions.NET.JavaScript.Parsing;

/// <summary>
/// Parses the text of an expression as an engine does before it runs it.
/// </summary>
internal static class ExpressionParser
{
    // The analysis refuses code that an engine runs.
    private static readonly ScriptPreparationOptions _options = new()
    {
        StaticAnalysis = false,
    };

    /// <exception cref="Acornima.ParseErrorException">The text has a syntax error.</exception>
    public static Prepared<Script> Parse(string text, bool isStrict)
    {
        try
        {
            return Engine.PrepareScript(text, strict: isStrict, options: _options);
        }
        catch (ScriptPreparationException exception) when (exception.InnerException is Exception error)
        {
            throw error;
        }
    }
}
