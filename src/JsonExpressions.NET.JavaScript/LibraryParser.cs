using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Acornima;
using Acornima.Ast;
using Jint;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// Parses each library once, as the body of a function that takes <c>module</c> and <c>exports</c>. Every engine shares
/// the result, also when the text is not valid.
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

    // Keyed by instance, so a result lives as long as its library.
    private static readonly ConditionalWeakTable<ExpressionLibrary, CacheEntry> _cache = [];

    public static Prepared<Script> Parse(string name, ExpressionLibrary library)
    {
        ParseResult result = GetResult(name, library);

        if (result.CreateFailure is not null)
        {
            throw result.CreateFailure(name);
        }

        return result.Script;
    }

    private static ParseResult GetResult(string name, ExpressionLibrary library)
    {
        CacheEntry entry = _cache.GetOrCreateValue(library);

        try
        {
            // The lock makes threads that start together parse once. An exception leaves the entry empty.
            lock (entry)
            {
                return entry.Result ??= ParseAsFunction(library.Source ?? string.Empty);
            }
        }
        catch (ScriptPreparationException exception)
        {
            // Jint wraps every exception, also this one.
            if (exception.InnerException is OutOfMemoryException outOfMemory)
            {
                ExceptionDispatchInfo.Throw(outOfMemory);
            }

            throw ContextErrors.CreateCannotBindException("library", name, exception.InnerException);
        }
    }

    private static ParseResult ParseAsFunction(string source)
    {
        Prepared<Script> script;
        try
        {
            script = Engine.PrepareScript(string.Concat(Prefix, source, Suffix));
        }
        catch (ScriptPreparationException exception) when (IsCausedByText(exception))
        {
            return new ParseResult(default, DescribeFailure(source, exception.InnerException));
        }

        if (script.Program?.Body is not [ExpressionStatement { Expression: FunctionExpression }])
        {
            return new ParseResult(
                default,
                name => new ArgumentException(
                    $"The context library '{name}' is not one complete script. It probably has a closing brace without "
                    + "an opening one."));
        }

        return new ParseResult(script, CreateFailure: null);
    }

    private static Func<string, ArgumentException> DescribeFailure(string source, Exception? cause)
    {
        if (IsModule(source))
        {
            return name => new ArgumentException(
                $"The context library '{name}' is an ES module, which is not supported. Use the library's UMD or "
                + "CommonJS file instead.");
        }

        if (cause is not ParseErrorException error)
        {
            return name => ContextErrors.CreateCannotBindException("library", name, cause);
        }

        int column = error.LineNumber == 1 ? error.Column - Prefix.Length : error.Column;
        string message = $"{error.Description} (<anonymous>:{error.LineNumber}:{column + 1})";

        return name => ContextErrors.CreateCannotBindException(
            "library",
            name,
            JavaScriptErrorException.Create("SyntaxError", message));
    }

    private static bool IsModule(string source)
    {
        try
        {
            Prepared<Module> module = Engine.PrepareModule(source, options: _moduleOptions);

            return module.Program?.Body.Any(node => node is ImportDeclaration or ExportDeclaration) ?? false;
        }
        catch (ScriptPreparationException exception) when (IsCausedByText(exception))
        {
            return false;
        }
    }

    // Jint reports text nested too deeply with its own exception. Any other cause, such as too little stack, comes from
    // the thread or the process, so the same text can be parsed later.
    private static bool IsCausedByText(ScriptPreparationException exception)
    {
        return exception.InnerException is ParseErrorException or ScriptPreparationException;
    }

    private sealed class CacheEntry
    {
        public ParseResult? Result { get; set; }
    }

    // The failure is created for each expression, because it uses the library's name in that context.
    private sealed record ParseResult(Prepared<Script> Script, Func<string, ArgumentException>? CreateFailure);
}
