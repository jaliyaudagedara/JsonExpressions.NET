using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Text.Json.Nodes;
using JsonExpressions.NET.CSharp.Expressions;
using JsonExpressions.NET.CSharp.Functions;
using JsonExpressions.NET.CSharp.Parsing;
using JsonExpressions.NET.CSharp.Values;

namespace JsonExpressions.NET.CSharp;

/// <summary>
/// Evaluates C# expressions. It is thread-safe: create one and reuse it, because a new one compiles every expression
/// again.
/// </summary>
/// <remarks>
/// An expression can do anything the app can, and can't be stopped while it runs. Only run expressions from people you
/// trust.
/// </remarks>
public sealed class CSharpExpressionLanguage : IExpressionLanguage
{
    internal const int CacheCapacity = 2_000;

    internal const string LanguageName = "C#";

    internal const string DynamicCodeMessage =
        "Expressions are compiled while the app runs, which Native AOT does not support.";

    internal const string UnreferencedCodeMessage =
        "An expression can use any type and member, and trimming can remove them.";

    private readonly ExpressionCache<string, ParsedExpression> _parsedExpressions = new(CacheCapacity);

    private readonly ExpressionCache<ExpressionKey, CompiledExpression> _compiledExpressions = new(CacheCapacity);

    private readonly ResultSerializer _resultSerializer;

    private readonly CompiledCode _compiledCode;

    private int _compileCount;

    /// <summary>
    /// Creates a language without functions and libraries. To add them, use a
    /// <see cref="CSharpExpressionLanguageBuilder"/>.
    /// </summary>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option has a value that is not allowed.</exception>
    [RequiresDynamicCode(DynamicCodeMessage)]
    [RequiresUnreferencedCode(UnreferencedCodeMessage)]
    public CSharpExpressionLanguage(CSharpExpressionLanguageOptions? options = null)
    {
        options ??= new CSharpExpressionLanguageOptions();

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxResultLength);

        _resultSerializer = new ResultSerializer(options.MaxResultLength);
        _compiledCode = CompiledCode.Default;
    }

    private CSharpExpressionLanguage(ResultSerializer resultSerializer, CompiledCode compiledCode)
    {
        _resultSerializer = resultSerializer;
        _compiledCode = compiledCode;
    }

    /// <inheritdoc/>
    public string Name => LanguageName;

    /// <summary>
    /// Gets how many expressions were compiled, without those that the cache had.
    /// </summary>
    internal int CompileCount => _compileCount;

    /// <summary>
    /// Gets the assembly with the functions that were added last.
    /// </summary>
    internal Assembly? FunctionsAssembly => _compiledCode.Functions.Assemblies.LastOrDefault();

    /// <summary>
    /// Gives a language that also has these usings, references, functions and libraries, or this one when nothing is
    /// new.
    /// </summary>
    /// <param name="usings">In any order.</param>
    /// <param name="references">In any order.</param>
    /// <param name="functions">In the ordinal order of their names.</param>
    /// <param name="libraries">In the ordinal order of their names.</param>
    /// <exception cref="InvalidOperationException">C# cannot use one of them.</exception>
    internal CSharpExpressionLanguage With(
        IReadOnlyList<string> usings,
        IReadOnlyList<Assembly> references,
        IReadOnlyList<CSharpFunction> functions,
        IReadOnlyList<KeyValuePair<string, Type>> libraries)
    {
        CompiledCode compiledCode = _compiledCode.With(usings, references, functions, libraries);

        return ReferenceEquals(compiledCode, _compiledCode)
            ? this
            : new CSharpExpressionLanguage(_resultSerializer, compiledCode);
    }

    /// <inheritdoc/>
    int IExpressionLanguage.FindExpressionEnd(string code)
    {
        ArgumentNullException.ThrowIfNull(code);

        return ExpressionEnd.Find(code);
    }

    /// <inheritdoc/>
    JsonNode? IExpressionLanguage.Evaluate(
        string expression,
        ExpressionContext expressionContext,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(expressionContext);

        CompiledExpression compiledExpression = GetCompiled(expression, expressionContext, cancellationToken);

        // A running expression cannot be stopped. Writing its result asks the token again.
        return Run(compiledExpression, expressionContext, cancellationToken);
    }

    /// <exception cref="ArgumentException">A variable has the name of a function or a library.</exception>
    /// <exception cref="InvalidOperationException">The expression does not compile.</exception>
    internal CompiledExpression GetCompiled(
        string text,
        ExpressionContext expressionContext,
        CancellationToken cancellationToken)
    {
        _compiledCode.CheckVariableNames(expressionContext);

        ParsedExpression parsedExpression = _parsedExpressions.GetOrAdd(
            text,
            ExpressionParser.ParseMethodBody,
            cancellationToken);
        List<string> variableNames = [.. parsedExpression.Identifiers.Where(expressionContext.Variables.ContainsKey)];
        CompiledExpression compiledExpression = _compiledExpressions.GetOrAdd(
            new ExpressionKey(text, string.Join(',', variableNames)),
            _ => Compile(parsedExpression, variableNames, cancellationToken),
            cancellationToken);

        // The caches ask the token only for what they do not have yet.
        cancellationToken.ThrowIfCancellationRequested();

        return compiledExpression.Error is null ? compiledExpression : throw compiledExpression.Error.ToException();
    }

    private CompiledExpression Compile(
        ParsedExpression parsedExpression,
        List<string> variableNames,
        CancellationToken cancellationToken)
    {
        Interlocked.Increment(ref _compileCount);

        return ExpressionCompiler.Compile(parsedExpression, variableNames, _compiledCode, cancellationToken);
    }

    private JsonNode? Run(
        CompiledExpression compiledExpression,
        ExpressionContext expressionContext,
        CancellationToken cancellationToken)
    {
        JsonExpressionValue?[] variables =
        [
            .. compiledExpression.VariableNames.Select(
                name => JsonExpressionValue.FromNode(expressionContext.Variables[name])),
        ];
        CultureInfo culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            // Inside too, because a LINQ query runs only when its result is written.
            return _resultSerializer.Serialize(
                compiledExpression.Run(variables, _compiledCode.Functions.Delegates),
                cancellationToken);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    // The name of a variable has no comma, so two lists of names never give the same text.
    private readonly record struct ExpressionKey(string Text, string VariableNames);
}
