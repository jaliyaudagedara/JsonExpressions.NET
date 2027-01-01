using Acornima.Ast;
using Jint;
using JsonExpressions.NET.JavaScript.Parsing;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// A JavaScript library: the text of one UMD or CommonJS file. ES modules don't work.
/// </summary>
/// <remarks>
/// It is thread-safe. Create each library once and reuse it: its text is parsed only once.
/// </remarks>
public sealed class JavaScriptLibrary
{
    private readonly Lock _parseLock = new();

    private readonly string _text;

    private Prepared<Script>? _preparedScript;

    private JavaScriptLibrary(string text)
    {
        _text = text;
    }

    /// <summary>
    /// Creates a library from its text.
    /// </summary>
    /// <param name="text">The text of the library.</param>
    /// <returns>The library.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="text"/> is empty.</exception>
    public static JavaScriptLibrary FromText(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);

        return new JavaScriptLibrary(text);
    }

    /// <summary>
    /// Creates a library from a file.
    /// </summary>
    /// <param name="path">The path of the file.</param>
    /// <returns>The library.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="path"/> or the file is empty.</exception>
    /// <exception cref="IOException">The file can't be read.</exception>
    /// <exception cref="UnauthorizedAccessException">The app may not read the file.</exception>
    public static JavaScriptLibrary FromFile(string path)
    {
        string text = File.ReadAllText(path);

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new ArgumentException($"The library file '{path}' has no text.", nameof(path));
        }

        return new JavaScriptLibrary(text);
    }

    // Threads that start together parse once. Not a Lazy: it would keep a failure, and a valid library can fail to
    // parse on a thread with a small stack.
    internal Prepared<Script> Parse()
    {
        lock (_parseLock)
        {
            return _preparedScript ??= LibraryParser.Parse(_text);
        }
    }
}
