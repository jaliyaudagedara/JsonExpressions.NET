using System.Diagnostics;
using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Acornima.Ast;
using Jint;
using Jint.Constraints;
using Jint.Native;
using Jint.Runtime;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// Evaluates expressions as JavaScript with Jint. Each expression runs in a new engine, so nothing one expression
/// declares or changes is seen by the next, and the context data is never changed.
/// </summary>
/// <remarks>
/// Context data is bound as plain JavaScript values. A context name that JavaScript reserves, such as <c>class</c>,
/// fails with <see cref="ArgumentException"/>. A context number the expression returns unchanged keeps its source
/// text, such as <c>10.10</c>, and an integer beyond +/-(2^53 - 1) is a <c>BigInt</c>, so it stays exact.
/// The text of a context function is a JavaScript function, such as <c>value => value * 2</c>. Text that is not one
/// fails every expression with a <see cref="JsonExpressionException"/> whose inner <see cref="ArgumentException"/>
/// names the function.
/// The text of a context library is a script that sets <c>module.exports</c> or adds to <c>exports</c>, as a UMD or
/// CommonJS file does. An ES module is not supported, and <c>require</c> is not defined. A library is parsed once for
/// each <see cref="ExpressionLibrary"/> instance, and runs again in each expression that reads its name, when it is
/// first read. Text that cannot be parsed fails every expression, and a library that throws or exports nothing fails
/// each expression that reads it, with a <see cref="JsonExpressionException"/> whose inner
/// <see cref="ArgumentException"/> names the library. Passing a limit while a library loads fails with the
/// same exception as in the expression itself.
/// The result is converted with <c>JSON.stringify</c> rules: <c>undefined</c> gives <see langword="null"/>, a
/// <c>BigInt</c> gives its integer, and a <c>Promise</c> is replaced by its settled value. A result that is itself a
/// function, unless its <c>toJSON</c> gives a value, fails with <see cref="InvalidOperationException"/>. .NET access
/// is off. The instance is immutable and safe to share between threads. A thrown value, a rejected <c>Promise</c> or
/// recursion past <see cref="JavaScriptExpressionLanguageOptions.MaxRecursionDepth"/> fails with
/// <see cref="JavaScriptErrorException"/>, and a timeout with <see cref="TimeoutException"/>.
/// </remarks>
public sealed class JavaScriptExpressionLanguage : IExpressionLanguage
{
    // The longest match timeout Regex accepts. The expression timeout is also the regex timeout.
    private const long MaxExpressionTimeoutMilliseconds = int.MaxValue - 1;

    private readonly JavaScriptExpressionLanguageOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="JavaScriptExpressionLanguage"/> class.
    /// </summary>
    /// <param name="options">The options, or <see langword="null"/> for the defaults.</param>
    /// <exception cref="ArgumentOutOfRangeException">
    /// A limit in <paramref name="options"/> is not positive, or
    /// <see cref="JavaScriptExpressionLanguageOptions.ExpressionTimeout"/> is longer than about 24.8 days.
    /// </exception>
    public JavaScriptExpressionLanguage(JavaScriptExpressionLanguageOptions? options = null)
    {
        options ??= new JavaScriptExpressionLanguageOptions();

        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.ExpressionTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            options.ExpressionTimeout,
            TimeSpan.FromMilliseconds(MaxExpressionTimeoutMilliseconds));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxStatements);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MemoryLimitBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxRecursionDepth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxResultLength);

        _options = options;
    }

    /// <summary>
    /// Gets the language name, <c>JavaScript</c>.
    /// </summary>
    public string Name => "JavaScript";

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
            // Before the deadline begins: a library is parsed once, not for each expression.
            List<KeyValuePair<string, Prepared<Script>>> libraries = new(context.Libraries.Count);
            foreach ((string name, ExpressionLibrary library) in context.Libraries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                libraries.Add(new(name, LibraryParser.Parse(name, library)));
            }

            Options engineOptions = new();
            Configure(engineOptions, deadline);
            using Engine engine = new(engineOptions);
            NumberSources numberSources = new();
            ResultSerializer serializer = new(engine, _options.MaxResultLength, numberSources, deadline);
            ContextBinder binder = new(engine, engineOptions.Json.MaxParseDepth, numberSources, deadline);

            // Never ended: the engine is used once, and a getter for a thrown error's name still needs the limit.
            deadline.Begin(_options.ExpressionTimeout, cancellationToken);
            long startTimestamp = Stopwatch.GetTimestamp();
            binder.Bind(context, libraries);
            JsValue value = Settle(engine.Evaluate(expression), startTimestamp, cancellationToken);
            JsonNode? result = serializer.Serialize(value);

            // Limits are checked only between steps, so the last step can have run past the time limit.
            deadline.Check();

            return result;
        }
        catch (Exception exception) when (
            exception is not OutOfMemoryException && cancellationToken.IsCancellationRequested)
        {
            // Not chained: an exception raised at the same moment may carry a whole thrown JavaScript value.
            throw new OperationCanceledException("The expression was cancelled.", cancellationToken);
        }
        catch (JavaScriptException exception)
        {
            throw JavaScriptErrorException.Create(exception.Error, exception.Message, deadline);
        }
        catch (PromiseRejectedException exception)
        {
            throw JavaScriptErrorException.Create(exception.RejectedValue, exception.Message, deadline);
        }
        catch (RecursionDepthOverflowException)
        {
            // Not chained: its CallChain names every function on the stack, and a name can be built from data.
            throw JavaScriptErrorException.Create(
                "RangeError",
                "A function was on the call stack more times than MaxRecursionDepth allows.");
        }
        catch (RegexMatchTimeoutException exception)
        {
            // Not chained: its Input holds the whole string that was being matched.
            throw new TimeoutException(
                $"A regular expression match did not finish within {exception.MatchTimeout}.");
        }
    }

    /// <inheritdoc/>
    bool IExpressionLanguage.SupportsFunction(ExpressionFunction contextFunction)
    {
        ArgumentNullException.ThrowIfNull(contextFunction);

        return contextFunction.Source is not null;
    }

    /// <inheritdoc/>
    bool IExpressionLanguage.SupportsLibrary(ExpressionLibrary contextLibrary)
    {
        ArgumentNullException.ThrowIfNull(contextLibrary);

        return contextLibrary.Source is not null;
    }

    private void Configure(Options engineOptions, OperationDeadlineConstraint deadline)
    {
        engineOptions
            .MaxStatements(_options.MaxStatements)
            .LimitMemory(_options.MemoryLimitBytes)
            .LimitRecursion(_options.MaxRecursionDepth);

        // The guard turns most runaway recursion into an error, but not all of it, and a .NET stack overflow ends the
        // process. Setting MaxExecutionStackCount would switch the guard off.
        engineOptions.Constraints.StackOverflowGuard = true;

        // The cancellation token does not interrupt a regex match, and Jint's own default is 10 seconds.
        engineOptions.Constraints.RegexTimeout = _options.ExpressionTimeout;

        // Otherwise Atomics.wait blocks the thread past every limit.
        engineOptions.AgentCanSuspend = false;

        engineOptions.TimeZone = TimeZoneInfo.Utc;
        engineOptions.Temporal.TimeZoneProvider = UtcDefaultTimeZoneProvider.Instance;
        engineOptions.Culture = CultureInfo.InvariantCulture;

        _options.ConfigureEngine?.Invoke(engineOptions);

        // After the hook, which could otherwise remove the time limit, the caller's cancellation and the document
        // timeout with WithoutConstraint.
        engineOptions.Constraint(deadline);
    }

    // Jint reports a promise that never settles in time as a rejection, the same as one the script rejected, so
    // the wait is ended by a token instead of a timeout.
    private JsValue Settle(JsValue value, long startTimestamp, CancellationToken cancellationToken)
    {
        if (!value.IsPromise())
        {
            return value;
        }

        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        TimeSpan timeLeft = _options.ExpressionTimeout - Stopwatch.GetElapsedTime(startTimestamp);
        timeoutSource.CancelAfter(timeLeft > TimeSpan.Zero ? timeLeft : TimeSpan.Zero);
        try
        {
            return value.UnwrapIfPromise(timeoutSource.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException($"The Promise did not settle within {_options.ExpressionTimeout}.");
        }
    }
}
