using Acornima.Ast;
using Jint;
using Jint.Constraints;
using Jint.Native;
using JsonExpressions.NET.JavaScript.Parsing;
using JsonExpressions.NET.Shared;

namespace JsonExpressions.NET.JavaScript.Engines;

/// <summary>
/// Parses new functions and libraries and runs each once, so a broken one fails when the language is built and not
/// in every expression.
/// </summary>
internal sealed class CodeCheck
{
    private readonly EngineConfiguration _configuration;

    private readonly OperationDeadlineConstraint _deadline = new();

    public CodeCheck(EngineConfiguration configuration)
    {
        _configuration = configuration;
    }

    /// <summary>
    /// Checks the new code, and adds it to the code that is checked already.
    /// </summary>
    /// <exception cref="InvalidOperationException">JavaScript cannot use a function or a library.</exception>
    public PreparedCode Prepare(
        PreparedCode checkedCode,
        KeyValuePair<string, string>[] functions,
        KeyValuePair<string, JavaScriptLibrary>[] libraries)
    {
        Options engineOptions = _configuration.CreateOptions(_deadline);
        using Engine engine = new(engineOptions);
        CodeBinder binder = new(engine);

        _deadline.Begin(_configuration.CodeCheckTimeout, CancellationToken.None);

        BuilderNames names = new(
            JavaScriptExpressionLanguage.LanguageName,
            ReservedNames.Contains,
            checkedCode.FindKind);

        // The new code can use the functions that were checked before, so the engine needs them too.
        List<KeyValuePair<string, JsValue>> createdFunctions = binder.CreateFunctions(checkedCode);
        List<KeyValuePair<string, Prepared<Script>>> newFunctions = CheckNewFunctions(
            binder,
            new FunctionParser(engineOptions.Strict),
            names,
            functions,
            createdFunctions);
        List<KeyValuePair<string, Prepared<Script>>> newLibraries = ParseNewLibraries(binder, names, libraries);

        // As in an expression: a library can read a function or another library by its name while it loads.
        binder.SetNames(createdFunctions, checkedCode.Libraries);
        RunLibraries(binder, binder.SetNames(functions: [], newLibraries));

        return checkedCode.With(newFunctions, newLibraries);
    }

    // Parses each new function and creates it, and adds what it created to createdFunctions.
    private static List<KeyValuePair<string, Prepared<Script>>> CheckNewFunctions(
        CodeBinder binder,
        FunctionParser parser,
        BuilderNames names,
        KeyValuePair<string, string>[] functions,
        List<KeyValuePair<string, JsValue>> createdFunctions)
    {
        List<KeyValuePair<string, Prepared<Script>>> newFunctions = new(functions.Length);
        foreach ((string name, string text) in functions)
        {
            names.Add(LanguageMessages.FunctionKind, name);

            // A dictionary can give a null text.
            if (string.IsNullOrWhiteSpace(text))
            {
                throw BuilderErrors.CreateRefusedException(
                    JavaScriptExpressionLanguage.LanguageName,
                    LanguageMessages.FunctionKind,
                    name,
                    LanguageMessages.FunctionHasNoText);
            }

            Prepared<Script> script = Run(binder, LanguageMessages.FunctionKind, name, () => parser.Parse(text));
            newFunctions.Add(new(name, script));
            createdFunctions.Add(new(
                name,
                Run(binder, LanguageMessages.FunctionKind, name, () => binder.CreateFunction(script))));
        }

        return newFunctions;
    }

    private static List<KeyValuePair<string, Prepared<Script>>> ParseNewLibraries(
        CodeBinder binder,
        BuilderNames names,
        KeyValuePair<string, JavaScriptLibrary>[] libraries)
    {
        List<KeyValuePair<string, Prepared<Script>>> newLibraries = new(libraries.Length);
        foreach ((string name, JavaScriptLibrary library) in libraries)
        {
            names.Add(LanguageMessages.LibraryKind, name);

            // A dictionary can give a null library.
            if (library is null)
            {
                throw BuilderErrors.CreateRefusedException(
                    JavaScriptExpressionLanguage.LanguageName,
                    LanguageMessages.LibraryKind,
                    name,
                    LanguageMessages.LibraryIsNull);
            }

            newLibraries.Add(new(name, Run(binder, LanguageMessages.LibraryKind, name, library.Parse)));
        }

        return newLibraries;
    }

    private static void RunLibraries(CodeBinder binder, IReadOnlyList<LibraryLoader> loaders)
    {
        foreach (LibraryLoader loader in loaders)
        {
            Run(binder, LanguageMessages.LibraryKind, loader.Name, loader.Read);
        }
    }

    // A failure that names its library already is passed on.
    private static T Run<T>(CodeBinder binder, string kind, string name, Func<T> step)
    {
        try
        {
            return step();
        }
        catch (Exception exception) when (!binder.LibraryFailures.Contains(exception))
        {
            throw BuilderErrors.CreateRefusedException(
                JavaScriptExpressionLanguage.LanguageName,
                kind,
                name,
                exception);
        }
    }
}
