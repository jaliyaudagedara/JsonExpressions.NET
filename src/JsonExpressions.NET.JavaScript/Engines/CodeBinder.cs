using Acornima.Ast;
using Jint;
using Jint.Native;

namespace JsonExpressions.NET.JavaScript.Engines;

/// <summary>
/// Gives the functions and libraries of a language to one engine.
/// </summary>
internal sealed class CodeBinder
{
    private readonly Engine _engine;

    public CodeBinder(Engine engine)
    {
        _engine = engine;
    }

    /// <summary>
    /// Gets the exceptions of libraries that failed to load. They name their library already, and have the same type as
    /// those of Jint.
    /// </summary>
    public HashSet<Exception> LibraryFailures { get; } = [];

    // Every function is created before any name is set, so creating one never depends on the order of the names.
    public void Bind(PreparedCode preparedCode)
    {
        SetNames(CreateFunctions(preparedCode), preparedCode.Libraries);
    }

    public List<KeyValuePair<string, JsValue>> CreateFunctions(PreparedCode preparedCode)
    {
        List<KeyValuePair<string, JsValue>> functions = new(preparedCode.Functions.Count);
        foreach ((string name, Prepared<Script> script) in preparedCode.Functions)
        {
            functions.Add(new(name, CreateFunction(script)));
        }

        return functions;
    }

    /// <summary>
    /// Sets the names of the functions and libraries. Returns the loaders in the order of <paramref name="libraries"/>.
    /// </summary>
    public IReadOnlyList<LibraryLoader> SetNames(
        IReadOnlyList<KeyValuePair<string, JsValue>> functions,
        IReadOnlyList<KeyValuePair<string, Prepared<Script>>> libraries)
    {
        List<LibraryLoader> loaders = new(libraries.Count);
        foreach ((string name, Prepared<Script> script) in libraries)
        {
            LibraryLoader loader = new(_engine, name, _engine.Evaluate(script), LibraryFailures);
            loader.Install();
            loaders.Add(loader);
        }

        foreach ((string name, JsValue function) in functions)
        {
            _engine.SetValue(name, function);
        }

        return loaders;
    }

    /// <exception cref="InvalidOperationException">The text does not give a function.</exception>
    public JsValue CreateFunction(Prepared<Script> script)
    {
        JsValue function = _engine.Evaluate(script);

        if (!function.IsCallable())
        {
            throw new InvalidOperationException("The text does not give a function.");
        }

        return function;
    }
}
