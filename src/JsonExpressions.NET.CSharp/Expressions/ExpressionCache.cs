namespace JsonExpressions.NET.CSharp.Expressions;

/// <summary>
/// Keeps values that take long to create, up to a number of them. When it is full, the least recently used one leaves.
/// </summary>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <typeparam name="TValue">The type of the values.</typeparam>
internal sealed class ExpressionCache<TKey, TValue>
    where TKey : notnull
    where TValue : class
{
    private readonly int _capacity;

    private readonly Lock _lock = new();

    private readonly Dictionary<TKey, LinkedListNode<Entry>> _nodes = [];

    // The most recently used one first.
    private readonly LinkedList<Entry> _entries = [];

    /// <param name="capacity">The number of values to keep.</param>
    public ExpressionCache(int capacity)
    {
        _capacity = capacity;
    }

    /// <summary>
    /// Gives the value of a key, and creates it when there is none.
    /// </summary>
    /// <remarks>
    /// Threads that ask for the same key at the same time create it once. When <paramref name="create"/> throws, only
    /// its caller gets the exception, and the next thread tries again.
    /// </remarks>
    /// <param name="key">The key.</param>
    /// <param name="create">Creates the value. It must not ask this cache for the same key.</param>
    /// <param name="cancellationToken">
    /// Stops waiting for another thread. It does not stop <paramref name="create"/>.
    /// </param>
    /// <exception cref="OperationCanceledException">The token was cancelled before there was a value.</exception>
    public TValue GetOrAdd(TKey key, Func<TKey, TValue> create, CancellationToken cancellationToken)
    {
        while (true)
        {
            // Before an entry is added: the others would wait for it, and nobody would create its value.
            cancellationToken.ThrowIfCancellationRequested();

            if (TryAddEntry(key, out Entry entry))
            {
                return Create(entry, create);
            }

            // Not a lock or a semaphore: the thread pool adds threads quickly only when its own wait for a task. The
            // entry can leave the cache meanwhile, and its value still comes.
            entry.Creation.Task.Wait(cancellationToken);

            if (entry.Creation.Task.Result is TValue value)
            {
                return value;
            }
        }
    }

    private TValue Create(Entry entry, Func<TKey, TValue> create)
    {
        TValue? value = null;
        try
        {
            value = create(entry.Key);

            return value;
        }
        finally
        {
            if (value is null)
            {
                Remove(entry);
            }

            entry.Creation.SetResult(value);
        }
    }

    // Gives the entry that is there, or a new one that the caller must fill.
    private bool TryAddEntry(TKey key, out Entry entry)
    {
        lock (_lock)
        {
            if (_nodes.TryGetValue(key, out LinkedListNode<Entry>? node))
            {
                _entries.Remove(node);
                _entries.AddFirst(node);
                entry = node.Value;

                return false;
            }

            if (_nodes.Count == _capacity)
            {
                _nodes.Remove(_entries.Last!.Value.Key);
                _entries.RemoveLast();
            }

            entry = new Entry(key, new TaskCompletionSource<TValue?>());
            _nodes.Add(key, _entries.AddFirst(entry));

            return true;
        }
    }

    private void Remove(Entry entry)
    {
        lock (_lock)
        {
            // It can have left the cache already, and the key can have a new entry.
            if (_nodes.TryGetValue(entry.Key, out LinkedListNode<Entry>? node) && ReferenceEquals(node.Value, entry))
            {
                _nodes.Remove(entry.Key);
                _entries.Remove(node);
            }
        }
    }

    // The creation gives null when it failed.
    private sealed record Entry(TKey Key, TaskCompletionSource<TValue?> Creation);
}
