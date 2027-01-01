using System.Globalization;
using Jint;
using Jint.Constraints;

namespace JsonExpressions.NET.JavaScript.Engines;

/// <summary>
/// The options of a language, copied when it is created.
/// </summary>
internal sealed class EngineConfiguration
{
    // The longest match timeout Regex accepts. The expression timeout is also the regex timeout.
    private const long MaxExpressionTimeoutMilliseconds = int.MaxValue - 1;

    // The first load of a library can need many times the memory of a later one: Jint compiles its regular expressions,
    // and keeps them with the parsed library.
    private const long LowestCodeCheckMaxMemoryBytes = 256L * 1024 * 1024;

    private readonly int _maxStatements;

    private readonly int _maxRecursionDepth;

    private readonly Action<Options>? _configureEngine;

    /// <param name="options">The options of the language.</param>
    /// <param name="shortestCodeCheckTimeout">
    /// The least time for checking new functions and libraries: the first load of a large library is slow.
    /// </param>
    public EngineConfiguration(JavaScriptExpressionLanguageOptions options, TimeSpan shortestCodeCheckTimeout)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.ExpressionTimeout, TimeSpan.Zero);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            options.ExpressionTimeout,
            TimeSpan.FromMilliseconds(MaxExpressionTimeoutMilliseconds));
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxStatements);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxRecursionDepth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxMemoryBytes);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.MaxResultLength);

        ExpressionTimeout = options.ExpressionTimeout;
        CodeCheckTimeout = ExpressionTimeout > shortestCodeCheckTimeout ? ExpressionTimeout : shortestCodeCheckTimeout;
        MaxMemoryBytes = options.MaxMemoryBytes;
        CodeCheckMaxMemoryBytes = Math.Max(MaxMemoryBytes, LowestCodeCheckMaxMemoryBytes);
        MaxResultLength = options.MaxResultLength;
        _maxStatements = options.MaxStatements;
        _maxRecursionDepth = options.MaxRecursionDepth;
        _configureEngine = options.ConfigureEngine;
    }

    public TimeSpan ExpressionTimeout { get; }

    public TimeSpan CodeCheckTimeout { get; }

    public long MaxMemoryBytes { get; }

    public long CodeCheckMaxMemoryBytes { get; }

    public int MaxResultLength { get; }

    public Options CreateOptions(OperationDeadlineConstraint deadlineConstraint, long maxMemoryBytes)
    {
        Options engineOptions = new();
        engineOptions
            .MaxStatements(_maxStatements)
            .LimitMemory(maxMemoryBytes)
            .LimitRecursion(_maxRecursionDepth);

        // A .NET stack overflow ends the process. Setting MaxExecutionStackCount would switch the guard off.
        engineOptions.Constraints.StackOverflowGuard = true;

        // The cancellation token does not interrupt a regex match, and Jint's own default is 10 seconds.
        engineOptions.Constraints.RegexTimeout = ExpressionTimeout;

        // Otherwise Atomics.wait blocks the thread past every limit.
        engineOptions.AgentCanSuspend = false;

        engineOptions.TimeZone = TimeZoneInfo.Utc;
        engineOptions.Culture = CultureInfo.InvariantCulture;

        _configureEngine?.Invoke(engineOptions);

        // After the callback, so that it cannot remove the time limit or the cancellation.
        // Jint knows the first by its type, and checks it between the steps of a built-in function too.
        engineOptions.Constraint(deadlineConstraint);
        engineOptions.Constraint(new EveryStatementDeadline(deadlineConstraint));

        return engineOptions;
    }
}
