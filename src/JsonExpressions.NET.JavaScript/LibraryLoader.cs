using Jint;
using Jint.Constraints;
using Jint.Native;
using Jint.Runtime;
using Jint.Runtime.Descriptors;
using Jint.Runtime.Interop;

namespace JsonExpressions.NET.JavaScript;

/// <summary>
/// Gives one context library to one engine as a global name. The library runs when its name is first read, so a library
/// the expression does not use never runs. A library that fails while it loads fails again on every later read.
/// </summary>
/// <remarks>
/// It is .NET code, so an expression cannot reach its state, or break it by replacing JavaScript's built-ins.
/// </remarks>
internal sealed class LibraryLoader
{
    private const string ExportsProperty = "exports";

    private readonly Engine _engine;

    private readonly string _name;

    private readonly JsValue _libraryFunction;

    private readonly OperationDeadlineConstraint _deadline;

    private readonly JsObject _originalExports;

    private readonly JsObject _module;

    private bool _isStarted;

    private ArgumentException? _failure;

    // The function is what LibraryParser makes of the library's text.
    public LibraryLoader(Engine engine, string name, JsValue libraryFunction, OperationDeadlineConstraint deadline)
    {
        _engine = engine;
        _name = name;
        _libraryFunction = libraryFunction;
        _deadline = deadline;
        _originalExports = new JsObject(engine);
        _module = JsObject.CreateFromEntries(engine, [new(ExportsProperty, _originalExports)]);
    }

    // The setter lets an expression declare or assign the name for itself, as it can with a function or data.
    public void Install()
    {
        ClrFunction get = new(_engine, _name, (_, _) => Read());
        ClrFunction set = new(_engine, _name, (_, arguments) => Replace(arguments.At(0)));

        _engine.Global.FastSetProperty(
            _name,
            new GetSetPropertyDescriptor(get, set, enumerable: false, configurable: true));
    }

    // A library that reads its own name while it loads gets what it has exported so far.
    private JsValue Read()
    {
        if (!_isStarted)
        {
            _isStarted = true;
            Load();
        }

        if (_failure is not null)
        {
            throw _failure;
        }

        return _module.Get(ExportsProperty);
    }

    // An exception that is not the library's fault, such as a limit or too little stack, is passed on as it is. The
    // library is still half loaded then, so later reads fail too.
    private void Load()
    {
        ArgumentException? failure = ContextErrors.CreateCannotBindException("library", _name, innerException: null);
        try
        {
            failure = Run();
        }
        finally
        {
            _failure = failure;
        }
    }

    private ArgumentException? Run()
    {
        try
        {
            _engine.Call(_libraryFunction, _originalExports, [_module, _originalExports]);

            bool hasExports = !ReferenceEquals(_module.Get(ExportsProperty), _originalExports)
                || _originalExports.GetOwnPropertyKeys().Count > 0;

            return hasExports
                ? null
                : new ArgumentException(
                    $"The context library '{_name}' does not export anything. It must set module.exports or add to "
                    + "exports, as a UMD or CommonJS file does.");
        }
        catch (JavaScriptException exception)
        {
            return ContextErrors.CreateCannotBindException("library", _name, exception, _deadline);
        }
        catch (InvalidOperationException exception)
        {
            // Jint throws it for what the engine does not offer, such as import() without a module loader.
            return ContextErrors.CreateCannotBindException("library", _name, exception);
        }
    }

    private JsValue Replace(JsValue value)
    {
        _engine.Global.FastSetProperty(
            _name,
            new PropertyDescriptor(value, writable: true, enumerable: true, configurable: true));

        return JsValue.Undefined;
    }
}
