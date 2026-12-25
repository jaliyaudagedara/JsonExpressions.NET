namespace JsonExpressions.NET;

/// <summary>
/// A library that expressions can use, added to a context with <see cref="ExpressionContext.WithLibrary"/>.
/// </summary>
/// <remarks>
/// Create a library once, for example in a static field, and pass the same instance to every context. A language can
/// prepare a library once for each instance, so a new instance for every context makes it do that work again. A library
/// made from text is immutable and safe to share between contexts, languages and threads. A library is trusted code, so
/// never build it from user input.
/// </remarks>
public sealed class ExpressionLibrary
{
    private ExpressionLibrary(string source)
    {
        Source = source;
    }

    /// <summary>
    /// Gets the library's text, written in an expression language, or <see langword="null"/> when the library was not
    /// given as text.
    /// </summary>
    public string? Source { get; }

    /// <summary>
    /// Creates a library from its text.
    /// </summary>
    /// <param name="source">
    /// The library, written in the evaluator's expression language. The language checks it when it evaluates an
    /// expression.
    /// </param>
    /// <returns>The library.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="source"/> is empty or white space.</exception>
    public static ExpressionLibrary FromText(string source)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(source);

        return new ExpressionLibrary(source);
    }

    /// <summary>
    /// Creates a library from a text file. The file is read once, by this call, so later changes to it are not seen.
    /// </summary>
    /// <param name="path">
    /// The path of the file. The text is read as UTF-8, unless the file starts with another byte order mark.
    /// </param>
    /// <returns>The library.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException">
    /// <paramref name="path"/> is empty, or the file is empty or has only white space.
    /// </exception>
    /// <exception cref="IOException">
    /// The file cannot be read, for example because it does not exist. Every exception of
    /// <see cref="File.ReadAllText(string)"/> is thrown unchanged.
    /// </exception>
    public static ExpressionLibrary FromFile(string path)
    {
        string source = File.ReadAllText(path);

        if (string.IsNullOrWhiteSpace(source))
        {
            throw new ArgumentException($"The library file '{path}' has no text.", nameof(path));
        }

        return new ExpressionLibrary(source);
    }
}
