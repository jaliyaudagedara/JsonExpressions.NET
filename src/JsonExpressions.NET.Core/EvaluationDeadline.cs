namespace JsonExpressions.NET;

/// <summary>
/// When one evaluation must end: after its time limit, or when the caller cancels.
/// </summary>
internal sealed class EvaluationDeadline : IDisposable
{
    private readonly TimeSpan _timeout;

    private readonly TimeProvider _timeProvider;

    private readonly CancellationTokenSource _cancellationTokenSource;

    private readonly long _startTimestamp;

    /// <param name="timeout">The time limit.</param>
    /// <param name="timeProvider">Measures elapsed time only: the timer of the token is always the system's.</param>
    /// <param name="callerToken">The token of the caller.</param>
    public EvaluationDeadline(TimeSpan timeout, TimeProvider timeProvider, CancellationToken callerToken)
    {
        _timeout = timeout;
        CallerToken = callerToken;
        _timeProvider = timeProvider;
        _cancellationTokenSource = CancellationTokenSource.CreateLinkedTokenSource(callerToken);
        _cancellationTokenSource.CancelAfter(timeout);
        _startTimestamp = timeProvider.GetTimestamp();
    }

    public CancellationToken CallerToken { get; }

    /// <summary>
    /// Gets the token for the language. It is cancelled by the caller and by the time limit.
    /// </summary>
    public CancellationToken Token => _cancellationTokenSource.Token;

    // Also true when the caller cancels, so read it before the token of the caller.
    // The token's timer runs on the thread pool, so it fires late when the pool is starved.
    public bool IsPassed => Token.IsCancellationRequested
        || (_timeout != Timeout.InfiniteTimeSpan
            && _timeProvider.GetElapsedTime(_startTimestamp) >= _timeout);

    /// <exception cref="OperationCanceledException">The caller cancelled.</exception>
    /// <exception cref="TimeoutException">The time limit has passed.</exception>
    public void ThrowIfPassed()
    {
        bool isPassed = IsPassed;
        CallerToken.ThrowIfCancellationRequested();

        if (isPassed)
        {
            throw CreateTimeoutException();
        }
    }

    public TimeoutException CreateTimeoutException()
    {
        return new TimeoutException($"The evaluation did not finish within {_timeout}.");
    }

    public void Dispose()
    {
        _cancellationTokenSource.Dispose();
    }
}
