namespace JsonExpressions.NET;

/// <summary>
/// When the work on one document must end: after its time limit, or when the caller cancels.
/// </summary>
internal sealed class DocumentDeadline : IDisposable
{
    private readonly TimeProvider _timeProvider;

    private readonly CancellationTokenSource _source;

    private readonly long _startTimestamp;

    /// <param name="timeout">The time limit.</param>
    /// <param name="timeProvider">Measures elapsed time only: the timer of the token is always the system's.</param>
    /// <param name="callerToken">The token of the caller.</param>
    public DocumentDeadline(TimeSpan timeout, TimeProvider timeProvider, CancellationToken callerToken)
    {
        Timeout = timeout;
        CallerToken = callerToken;
        _timeProvider = timeProvider;
        _source = CancellationTokenSource.CreateLinkedTokenSource(callerToken);
        _source.CancelAfter(timeout);
        _startTimestamp = timeProvider.GetTimestamp();
    }

    public TimeSpan Timeout { get; }

    public CancellationToken CallerToken { get; }

    /// <summary>
    /// Gets the token for the language. It is cancelled by the caller and by the time limit.
    /// </summary>
    public CancellationToken Token => _source.Token;

    // The token's timer runs on the thread pool, so it fires late when the pool is starved.
    public bool IsPassed => Token.IsCancellationRequested
        || (Timeout != System.Threading.Timeout.InfiniteTimeSpan
            && _timeProvider.GetElapsedTime(_startTimestamp) >= Timeout);

    public void Dispose()
    {
        _source.Dispose();
    }
}
