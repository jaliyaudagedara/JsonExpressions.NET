namespace JsonExpressions.NET.CSharp.Expressions;

/// <summary>
/// Keeps values that take long to create, up to a number of them. When it is full, the least recently used one leaves.
/// </summary>
/// <param name="capacity">The number of values to keep.</param>
/// <typeparam name="TKey">The type of the keys.</typeparam>
/// <typeparam name="TValue">The type of the values.</typeparam>
internal sealed class ExpressionCache<TKey, TValue>(int capacity)
    where TKey : notnull
    where TValue : class
{
    private readonly Lock _lock = new();

    private readonly Dictionary<TKey, LinkedListNode<Entry>> _nodes = [];

    // The most recently used one first.
    private readonly LinkedList<Entry> _entries = [];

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
        // An entry can leave the cache while threads wait for it. They still get its value.
        return GetEntry(key).Value.GetOrCreate(() => create(key), cancellationToken);
    }

    private Entry GetEntry(TKey key)
    {
        lock (_lock)
        {
            if (_nodes.TryGetValue(key, out LinkedListNode<Entry>? node))
            {
                _entries.Remove(node);
                _entries.AddFirst(node);

                return node.Value;
            }

            if (_nodes.Count == capacity)
            {
                _nodes.Remove(_entries.Last!.Value.Key);
                _entries.RemoveLast();
            }

            Entry entry = new(key, new CreatedOnce<TValue>());
            _nodes.Add(key, _entries.AddFirst(entry));

            return entry;
        }
    }

    private sealed record Entry(TKey Key, CreatedOnce<TValue> Value);
}
