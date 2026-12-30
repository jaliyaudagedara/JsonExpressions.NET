namespace JsonExpressions.NET.JavaScript.Engines;

/// <summary>
/// The exceptions of libraries that failed to load. They name their library already, and have the same type as those of
/// Jint.
/// </summary>
internal sealed class LibraryFailures
{
    private readonly List<InvalidOperationException> _failures = [];

    public void Add(InvalidOperationException failure)
    {
        _failures.Add(failure);
    }

    public bool Contains(Exception exception)
    {
        return _failures.Exists(failure => ReferenceEquals(failure, exception));
    }
}
