namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// Options for <see cref="JavaScriptExpressionLanguage"/>. Every limit applies to each expression on its own.
/// </summary>
public sealed class JavaScriptExpressionLanguageOptions
{
    /// <summary>
    /// Gets the time one expression may take in all: binding the context with its functions, the script with the
    /// libraries it loads, the wait for a <c>Promise</c> result and the result conversion. Parsing a library, which
    /// happens once, does not count. The default is 2 seconds. It must be greater than zero and at
    /// most <see cref="int.MaxValue"/> - 1 milliseconds (about 24.8 days), the longest match timeout
    /// <see cref="System.Text.RegularExpressions.Regex"/> accepts. There is no infinite value.
    /// </summary>
    /// <remarks>
    /// It is checked between steps, so one long built-in call can run past it. The expression then fails with
    /// <see cref="TimeoutException"/>, even when it gave a value. It also bounds each regular expression match on its
    /// own.
    /// </remarks>
    public TimeSpan ExpressionTimeout { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Gets the number of statements the script, and then the result conversion, may each run. Creating each context
    /// function counts on its own, and loading a library counts as part of the script. The default is 100,000.
    /// </summary>
    public int MaxStatements { get; init; } = 100_000;

    /// <summary>
    /// Gets the memory the script, and then the result conversion, may each allocate, in bytes. The default is
    /// 32 MiB. Creating each context function counts on its own, and loading a library counts as part of the script.
    /// Copying the context data does not count. Jint measures allocations on the evaluating thread, so the limit is
    /// approximate, not a quota.
    /// </summary>
    public long MemoryLimitBytes { get; init; } = 32L * 1024 * 1024;

    /// <summary>
    /// Gets how many times one function may appear on the call stack at once. The default is 256. Going past it
    /// fails with a <see cref="JavaScriptErrorException"/> whose <see cref="JavaScriptErrorException.ErrorName"/> is
    /// <c>RangeError</c>.
    /// </summary>
    public int MaxRecursionDepth { get; init; } = 256;

    /// <summary>
    /// Gets the longest result allowed, in characters of the result's JSON text. The default is 4 MiB
    /// (4,194,304 characters). Long strings and property names are counted while the text is built, so a result that
    /// repeats them fails before its whole text exists. Any other result is checked when its text is complete.
    /// </summary>
    public int MaxResultLength { get; init; } = 4 * 1024 * 1024;

    /// <summary>
    /// Gets a callback that changes the Jint engine options for each expression, or <see langword="null"/>.
    /// </summary>
    /// <remarks>
    /// <para>
    /// It runs once for each expression, and it may run on several threads at once, so it must be thread-safe. Create
    /// any object it gives Jint, such as a constraint, inside it: one instance shared between engines would share its
    /// state.
    /// </para>
    /// <para>
    /// It runs after the library has applied its limits and defaults, so it can replace them: for example the time
    /// zone (UTC by default, set through both <c>TimeZone</c> and <c>Temporal.TimeZoneProvider</c>), the culture
    /// (invariant by default) or a module loader for <c>import</c>. <see cref="ExpressionTimeout"/>, the evaluator's
    /// <see cref="JsonExpressionEvaluatorOptions.DocumentTimeout"/> and the caller's cancellation are set after it, so
    /// they always apply: <c>TimeoutInterval</c> can only shorten the time. Pass your cancellation token to the
    /// evaluator, not here.
    /// </para>
    /// <para>
    /// Some options make expressions unsafe to run from untrusted authors: removing the statement or memory limit,
    /// turning off the stack overflow guard, enabling .NET access, or adding a module loader that reads files.
    /// </para>
    /// </remarks>
    public Action<Jint.Options>? ConfigureEngine { get; init; }
}
