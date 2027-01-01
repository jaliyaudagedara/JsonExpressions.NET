using Acornima;
using Acornima.Ast;
using Jint;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.JavaScript.Parsing;

/// <summary>
/// Parses the text of a function as an expression in parentheses.
/// </summary>
internal sealed class FunctionParser
{
    // Makes a function declaration an expression.
    private const string Prefix = "(";

    // Ends a trailing comment first.
    private const string Suffix = "\n)";

    private readonly bool _isStrict;

    public FunctionParser(bool isStrict)
    {
        _isStrict = isStrict;
    }

    /// <exception cref="ArgumentException">There is no text.</exception>
    /// <exception cref="ParseErrorException">The text has a syntax error.</exception>
    /// <exception cref="ScriptPreparationException">The text is nested deeper than Jint allows.</exception>
    public Prepared<Script> Parse(string? text)
    {
        // A dictionary can give a null text.
        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException(LanguageMessages.FunctionHasNoText);
        }

        try
        {
            return Engine.PrepareScript(string.Concat(Prefix, text, Suffix), strict: _isStrict);
        }
        catch (ScriptPreparationException exception) when (exception.InnerException is ParseErrorException error)
        {
            // A bracket too few or too many fails in the brackets around the text, or after them.
            throw SyntaxErrorFinder.FindErrorInExpression(text, _isStrict) ?? error;
        }
    }
}
