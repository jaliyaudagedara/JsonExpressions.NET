namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// The limits for each JavaScript expression, and Jint's own options.
/// </summary>
/// <remarks>
/// Every limit must be greater than zero. A language copies the options when it is created.
/// </remarks>
public sealed class JavaScriptExpressionLanguageOptions
{
    /// <summary>
    /// Gets or sets the time that an expression may take. The default is 2 seconds. A longer one fails with a
    /// <see cref="TimeoutException"/>.
    /// </summary>
    /// <remarks>
    /// One long call to a built-in function, or reading very long code, can run past the limit. The longest value is
    /// about 24.8 days.
    /// </remarks>
    public TimeSpan ExpressionTimeout { get; set; } = TimeSpan.FromSeconds(2);

    /// <summary>
    /// Gets or sets how many statements an expression may run. The default is 1,000,000. Each call of a function counts
    /// too, also in <c>map</c> and <c>sort</c>. One that runs more fails with a
    /// <see cref="Jint.Runtime.StatementsCountOverflowException"/>.
    /// </summary>
    public int MaxStatements { get; set; } = 1_000_000;

    /// <summary>
    /// Gets or sets how many bytes of memory an expression may use, approximately. The default is 32 MiB. One that uses
    /// more fails with a <see cref="Jint.Runtime.MemoryLimitExceededException"/>, but one long call to a built-in
    /// function can use much more.
    /// </summary>
    public long MaxMemoryBytes { get; set; } = 32L * 1024 * 1024;

    /// <summary>
    /// Gets or sets how deep a function may call itself, approximately. The default is 256. A deeper call fails with a
    /// <see cref="Jint.Runtime.RecursionDepthOverflowException"/>.
    /// </summary>
    public int MaxRecursionDepth { get; set; } = 256;

    /// <summary>
    /// Gets or sets how many characters of JSON the result of an expression may have. The default is 4,194,304. A
    /// longer one fails with an <see cref="InvalidOperationException"/>.
    /// </summary>
    public int MaxResultLength { get; set; } = 4 * 1024 * 1024;

    /// <summary>
    /// Gets or sets a callback that changes Jint's own options.
    /// </summary>
    /// <remarks>
    /// It runs for every expression, on several threads at once. Set the same options every time, and create the
    /// objects that you give to Jint inside it. It can turn off limits, or open .NET and files to expressions.
    /// </remarks>
    public Action<Jint.Options>? ConfigureEngine { get; set; }
}
