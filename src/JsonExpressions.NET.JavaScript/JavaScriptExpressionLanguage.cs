using System.Diagnostics;
using System.Text.Json.Nodes;
using Jint;
using Jint.Constraints;
using Jint.Native;
using JsonExpressions.NET.JavaScript.Engines;
using JsonExpressions.NET.JavaScript.Parsing;
using JsonExpressions.NET.JavaScript.Values;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// Evaluates JavaScript expressions, with limits. It is thread-safe: create one and reuse it.
/// </summary>
/// <remarks>
/// Expressions can't use .NET or files, unless
/// <see cref="JavaScriptExpressionLanguageOptions.ConfigureEngine"/> opens them. If you don't trust their authors, also
/// run them in a separate process or container.
/// </remarks>
public sealed class JavaScriptExpressionLanguage : IExpressionLanguage
{
    internal const string LanguageName = "JavaScript";

    private static readonly TimeSpan _shortestCodeCheckTimeout = TimeSpan.FromMinutes(1);

    private readonly EngineConfiguration _engineConfiguration;

    private readonly PreparedCode _preparedCode;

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

    private JavaScriptExpressionLanguage(EngineConfiguration engineConfiguration, PreparedCode preparedCode)
    {
        _engineConfiguration = engineConfiguration;
        _preparedCode = preparedCode;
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
                _engineConfiguration,
                new CodeCheck(_engineConfiguration).Prepare(_preparedCode, functions, libraries));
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

        _preparedCode.CheckVariableNames(expressionContext.Variables.Keys);

        OperationDeadlineConstraint deadlineConstraint = new();
        Options engineOptions = _engineConfiguration.CreateOptions(
            deadlineConstraint,
            _engineConfiguration.MaxMemoryBytes);
        using Engine engine = new(engineOptions);
        EngineLimits engineLimits = new(engine, deadlineConstraint);
        NumberSources numberSources = new();
        ResultSerializer resultSerializer = new(
            engine,
            _engineConfiguration.MaxResultLength,
            numberSources,
            engineLimits);
        VariableBinder variableBinder = new(
            engine,
            engineOptions.Json.MaxParseDepth,
            numberSources,
            engineLimits);

        // Never ended: the engine is used once.
        deadlineConstraint.Begin(_engineConfiguration.ExpressionTimeout, cancellationToken);
        long startTimestamp = Stopwatch.GetTimestamp();
        new CodeBinder(engine).Bind(_preparedCode);
        variableBinder.Bind(expressionContext.Variables);
        JsValue value = Settle(engine.Evaluate(expression), startTimestamp, cancellationToken);
        JsonNode? result = resultSerializer.Serialize(value);

        // The last step can have run past the time limit.
        deadlineConstraint.Check();

        return result;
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
        TimeSpan timeLeft = _engineConfiguration.ExpressionTimeout - Stopwatch.GetElapsedTime(startTimestamp);
        timeoutSource.CancelAfter(timeLeft > TimeSpan.Zero ? timeLeft : TimeSpan.Zero);
        try
        {
            return value.UnwrapIfPromise(timeoutSource.Token);
        }
        catch (OperationCanceledException)
            when (timeoutSource.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"The Promise did not settle within {_engineConfiguration.ExpressionTimeout}.");
        }
    }
}
