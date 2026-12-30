using Acornima;
using Acornima.Ast;
using Jint;

namespace JsonExpressions.NET.JavaScript.Parsing;

/// <summary>
/// Parses the text of a library as the body of a function that takes <c>module</c> and <c>exports</c>.
/// </summary>
internal static class LibraryParser
{
    private const string Prefix = "(function (module, exports) {";

    // Ends a trailing comment first.
    private const string Suffix = "\n})";

    private static readonly ModulePreparationOptions _moduleOptions = new()
    {
        StaticAnalysis = false,
    };

    /// <exception cref="ParseErrorException">The text has a syntax error.</exception>
    /// <exception cref="InvalidOperationException">The text is an ES module.</exception>
    /// <exception cref="ScriptPreparationException">The text is nested deeper than Jint allows.</exception>
    public static Prepared<Script> Parse(string text)
    {
        try
        {
            return Engine.PrepareScript(string.Concat(Prefix, text, Suffix));
        }
        catch (ScriptPreparationException exception) when (exception.InnerException is ParseErrorException error)
        {
            if (IsModule(text))
            {
                throw new InvalidOperationException(
                    "The library is an ES module, which is not supported. Use the library's UMD or CommonJS file "
                    + "instead.");
            }

            // A brace too few or too many fails in the function around the text, or after it.
            throw SyntaxErrorFinder.FindErrorInFunctionBody(text) ?? error;
        }
    }

    private static bool IsModule(string text)
    {
        try
        {
            Prepared<Module> module = Engine.PrepareModule(text, options: _moduleOptions);

            return module.Program?.Body.Any(node => node is ImportDeclaration or ExportDeclaration) ?? false;
        }
        catch (ScriptPreparationException)
        {
            return false;
        }
    }
}
