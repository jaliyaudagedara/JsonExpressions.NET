using Jint;
using Jint.Native;
using Jint.Runtime;
using Jint.Runtime.Descriptors;
using Jint.Runtime.Interop;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.JavaScript.Engines;

/// <summary>
/// Gives one library to one engine. The library runs when its name is first read.
/// </summary>
/// <remarks>
/// It is .NET code, so an expression cannot reach its state or break it by replacing JavaScript's built-ins.
/// </remarks>
internal sealed class LibraryLoader
{
    private const string ExportsProperty = "exports";

    private readonly Engine _engine;

    private readonly JsValue _libraryFunction;

    private readonly HashSet<Exception> _failures;

    private readonly JsObject _originalExports;

    private readonly JsObject _module;

    private bool _isStarted;

    // The function is what LibraryParser makes of the library's text.
    public LibraryLoader(
        Engine engine,
        string name,
        JsValue libraryFunction,
        HashSet<Exception> failures)
    {
        _engine = engine;
        Name = name;
        _libraryFunction = libraryFunction;
        _failures = failures;
        _originalExports = new JsObject(engine);
        _module = JsObject.CreateFromEntries(engine, [new(ExportsProperty, _originalExports)]);
    }

    public string Name { get; }

    // The setter lets an expression declare or assign the name for itself, as it can with a function or a variable.
    public void Install()
    {
        ClrFunction get = new(_engine, Name, (_, _) => Read());
        ClrFunction set = new(_engine, Name, (_, arguments) => Replace(arguments.At(0)));

        _engine.Global.FastSetProperty(
            Name,
            new GetSetPropertyDescriptor(get, set, enumerable: false, configurable: true));
    }

    // A library that reads its own name while it loads gets what it has exported so far.
    public JsValue Read()
    {
        if (!_isStarted)
        {
            _isStarted = true;
            Load();
        }

        return _module.Get(ExportsProperty);
    }

    private void Load()
    {
        try
        {
            _engine.Call(_libraryFunction, _originalExports, [_module, _originalExports]);
        }
        catch (JavaScriptException exception)
        {
            throw CreateFailure(exception);
        }

        if (ReferenceEquals(_module.Get(ExportsProperty), _originalExports)
            && _originalExports.GetOwnPropertyKeys().Count == 0)
        {
            throw CreateFailure(
                new InvalidOperationException(
                    "The library does not export anything. It must set module.exports or add to exports, as a UMD "
                    + "or CommonJS file does."));
        }
    }

    private InvalidOperationException CreateFailure(Exception cause)
    {
        InvalidOperationException failure = BuilderErrors.CreateRefusedException(
            JavaScriptExpressionLanguage.LanguageName,
            LanguageMessages.LibraryKind,
            Name,
            cause);
        _failures.Add(failure);

        return failure;
    }

    private JsValue Replace(JsValue value)
    {
        _engine.Global.FastSetProperty(
            Name,
            new PropertyDescriptor(value, writable: true, enumerable: true, configurable: true));

        return JsValue.Undefined;
    }
}
