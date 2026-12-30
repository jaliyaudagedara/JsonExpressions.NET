namespace JsonExpressions.NET.CSharp.Expressions;

/// <summary>
/// A value that the first thread to ask for it creates, while the others wait.
/// </summary>
/// <typeparam name="TValue">The type of the value.</typeparam>
internal sealed class CreatedOnce<TValue>
    where TValue : class
{
    private readonly Lock _lock = new();

    private volatile TValue? _value;

    // Ends when the thread that creates the value is done, also when it failed.
    private Task? _creating;

    /// <summary>
    /// Gives the value, and creates it when there is none.
    /// </summary>
    /// <remarks>
    /// When <paramref name="create"/> throws, only its caller gets the exception, and the next thread tries again.
    /// </remarks>
    /// <param name="create">Creates the value. It must not ask for this value itself.</param>
    /// <param name="cancellationToken">
    /// Stops waiting for another thread. It does not stop <paramref name="create"/>.
    /// </param>
    /// <exception cref="OperationCanceledException">The token was cancelled before there was a value.</exception>
    public TValue GetOrCreate(Func<TValue> create, CancellationToken cancellationToken)
    {
        while (_value is null)
        {
            cancellationToken.ThrowIfCancellationRequested();
            TaskCompletionSource? created = StartCreating(out Task creating);

            if (created is null)
            {
                // Not a lock or a semaphore: the thread pool adds threads quickly only when its own wait for a task.
                creating.Wait(cancellationToken);
            }
            else
            {
                Create(create, created);
            }
        }

        return _value;
    }

    // Gives null when another thread is creating the value, or has just done so.
    private TaskCompletionSource? StartCreating(out Task creating)
    {
        lock (_lock)
        {
            if (_value is not null || _creating is not null)
            {
                creating = _creating ?? Task.CompletedTask;

                return null;
            }

            TaskCompletionSource created = new(TaskCreationOptions.RunContinuationsAsynchronously);
            creating = _creating = created.Task;

            return created;
        }
    }

    private void Create(Func<TValue> create, TaskCompletionSource created)
    {
        try
        {
            _value = create();
        }
        finally
        {
            lock (_lock)
            {
                _creating = null;
            }

            created.SetResult();
        }
    }
}
