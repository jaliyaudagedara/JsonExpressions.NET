using System.Diagnostics;
using System.Text.Json.Nodes;
using Jint;
using Jint.Constraints;
using Jint.Native;
using JsonExpressions.NET.JavaScript.Engines;
using JsonExpressions.NET.JavaScript.Parsing;
using JsonExpressions.NET.JavaScript.Values;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// Evaluates JavaScript expressions, with limits. It is thread-safe: create one and reuse it.
/// </summary>
/// <remarks>
/// Expressions can't use .NET or files, unless
/// <see cref="JavaScriptExpressionLanguageOptions.ConfigureEngine"/> opens them.
/// </remarks>
public sealed class JavaScriptExpressionLanguage : IExpressionLanguage
{
    internal const string LanguageName = "JavaScript";

    private static readonly TimeSpan _shortestCodeCheckTimeout = TimeSpan.FromMinutes(1);

    private readonly EngineConfiguration _configuration;

    private readonly PreparedCode _code;

    /// <summary>
    /// Creates a language without functions and libraries. To add them, use a
    /// <see cref="JavaScriptExpressionLanguageBuilder"/>.
    /// </summary>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException">An option has a value that is not allowed.</exception>
    public JavaScriptExpressionLanguage(JavaScriptExpressionLanguageOptions? options = null)
        : this(options ?? new JavaScriptExpressionLanguageOptions(), _shortestCodeCheckTimeout)
    {
    }

    // For a test of the time limit that does not wait a minute.
    internal JavaScriptExpressionLanguage(
        JavaScriptExpressionLanguageOptions options,
        TimeSpan shortestCodeCheckTimeout)
        : this(new EngineConfiguration(options, shortestCodeCheckTimeout), PreparedCode.None)
    {
    }

    private JavaScriptExpressionLanguage(EngineConfiguration configuration, PreparedCode code)
    {
        _configuration = configuration;
        _code = code;
    }

    /// <inheritdoc/>
    public string Name => LanguageName;

    /// <summary>
    /// Gives a language that also has these functions and libraries, or this one when nothing is new.
    /// </summary>
    /// <param name="functions">In the ordinal order of their names.</param>
    /// <param name="libraries">In the ordinal order of their names.</param>
    /// <exception cref="InvalidOperationException">JavaScript cannot use a function or a library.</exception>
    internal JavaScriptExpressionLanguage With(
        KeyValuePair<string, string>[] functions,
        KeyValuePair<string, JavaScriptLibrary>[] libraries)
    {
        return functions.Length == 0 && libraries.Length == 0
            ? this
            : new JavaScriptExpressionLanguage(
                _configuration,
                new CodeCheck(_configuration).Prepare(_code, functions, libraries));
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
        ExpressionContext context,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(context);

        OperationDeadlineConstraint deadline = new();
        try
        {
            Options engineOptions = new();
            _configuration.Apply(engineOptions, deadline);
            using Engine engine = new(engineOptions);
            NumberSources numberSources = new();
            ResultSerializer serializer = new(engine, _configuration.MaxResultLength, numberSources, deadline);
            VariableBinder binder = new(engine, engineOptions.Json.MaxParseDepth, numberSources, deadline);

            // Never ended: the engine is used once.
            deadline.Begin(_configuration.ExpressionTimeout, cancellationToken);
            long startTimestamp = Stopwatch.GetTimestamp();
            new CodeBinder(engine).Bind(_code);
            _code.CheckVariableNames(context.Variables.Keys);
            binder.Bind(context.Variables);
            JsValue value = Settle(engine.Evaluate(expression), startTimestamp, cancellationToken);
            JsonNode? result = serializer.Serialize(value);

            // Limits are checked only between statements, so the last one can have run past the time limit.
            deadline.Check();

            return result;
        }
        catch (Exception) when (cancellationToken.IsCancellationRequested)
        {
            throw new OperationCanceledException(LanguageMessages.ExpressionCancelled, cancellationToken);
        }
    }

    /// <inheritdoc/>
    void IExpressionLanguage.Validate(
        string expression,
        IReadOnlySet<string> variableNames,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(expression);
        ArgumentNullException.ThrowIfNull(variableNames);
        cancellationToken.ThrowIfCancellationRequested();

        // Only the options of the engine say whether it is strict.
        Options engineOptions = new();
        _configuration.Apply(engineOptions, new OperationDeadlineConstraint());
        _code.CheckVariableNames(variableNames);
        ExpressionParser.Parse(expression, engineOptions.Strict);
    }

    // A token ends the wait: with a timeout, Jint reports a promise that never settles as a rejected one.
    private JsValue Settle(JsValue value, long startTimestamp, CancellationToken cancellationToken)
    {
        if (!value.IsPromise())
        {
            return value;
        }

        using CancellationTokenSource timeoutSource =
            CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        TimeSpan timeLeft = _configuration.ExpressionTimeout - Stopwatch.GetElapsedTime(startTimestamp);
        timeoutSource.CancelAfter(timeLeft > TimeSpan.Zero ? timeLeft : TimeSpan.Zero);
        try
        {
            return value.UnwrapIfPromise(timeoutSource.Token);
        }
        catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested)
        {
            throw new TimeoutException($"The Promise did not settle within {_configuration.ExpressionTimeout}.");
        }
    }
}
