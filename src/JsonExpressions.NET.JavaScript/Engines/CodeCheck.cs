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
    private readonly EngineConfiguration _engineConfiguration;

    private readonly OperationDeadlineConstraint _deadlineConstraint = new();

    public CodeCheck(EngineConfiguration engineConfiguration)
    {
        _engineConfiguration = engineConfiguration;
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
        Options engineOptions = _engineConfiguration.CreateOptions(
            _deadlineConstraint,
            _engineConfiguration.CodeCheckMaxMemoryBytes);
        using Engine engine = new(engineOptions);
        CodeBinder codeBinder = new(engine);

        _deadlineConstraint.Begin(_engineConfiguration.CodeCheckTimeout, CancellationToken.None);

        BuilderNames builderNames = new(
            JavaScriptExpressionLanguage.LanguageName,
            ReservedNames.Contains,
            checkedCode.FindKind);

        // The new code can use the functions that were checked before, so the engine needs them too.
        List<KeyValuePair<string, JsValue>> createdFunctions = codeBinder.CreateFunctions(checkedCode);
        List<KeyValuePair<string, Prepared<Script>>> newFunctions = CheckNewFunctions(
            codeBinder,
            new FunctionParser(engineOptions.Strict),
            builderNames,
            functions,
            createdFunctions);
        List<KeyValuePair<string, Prepared<Script>>> newLibraries = ParseNewLibraries(
            codeBinder,
            builderNames,
            libraries);

        // As in an expression: a library can read a function or another library by its name while it loads.
        codeBinder.SetNames(createdFunctions, checkedCode.Libraries);
        RunLibraries(codeBinder, codeBinder.SetNames(functions: [], newLibraries));

        return checkedCode.With(newFunctions, newLibraries);
    }

    // Parses each new function and creates it, and adds what it created to createdFunctions.
    private static List<KeyValuePair<string, Prepared<Script>>> CheckNewFunctions(
        CodeBinder codeBinder,
        FunctionParser functionParser,
        BuilderNames builderNames,
        KeyValuePair<string, string>[] functions,
        List<KeyValuePair<string, JsValue>> createdFunctions)
    {
        List<KeyValuePair<string, Prepared<Script>>> newFunctions = new(functions.Length);
        foreach ((string name, string text) in functions)
        {
            builderNames.Add(LanguageMessages.FunctionKind, name);

            // A dictionary can give a null text.
            if (string.IsNullOrWhiteSpace(text))
            {
                throw BuilderErrors.CreateRefusedException(
                    JavaScriptExpressionLanguage.LanguageName,
                    LanguageMessages.FunctionKind,
                    name,
                    LanguageMessages.FunctionHasNoText);
            }

            Prepared<Script> script = Run(
                codeBinder,
                LanguageMessages.FunctionKind,
                name,
                () => functionParser.Parse(text));
            newFunctions.Add(new(name, script));
            createdFunctions.Add(new(
                name,
                Run(codeBinder, LanguageMessages.FunctionKind, name, () => codeBinder.CreateFunction(script))));
        }

        return newFunctions;
    }

    private static List<KeyValuePair<string, Prepared<Script>>> ParseNewLibraries(
        CodeBinder codeBinder,
        BuilderNames builderNames,
        KeyValuePair<string, JavaScriptLibrary>[] libraries)
    {
        List<KeyValuePair<string, Prepared<Script>>> newLibraries = new(libraries.Length);
        foreach ((string name, JavaScriptLibrary library) in libraries)
        {
            builderNames.Add(LanguageMessages.LibraryKind, name);

            // A dictionary can give a null library.
            if (library is null)
            {
                throw BuilderErrors.CreateRefusedException(
                    JavaScriptExpressionLanguage.LanguageName,
                    LanguageMessages.LibraryKind,
                    name,
                    LanguageMessages.LibraryIsNull);
            }

            newLibraries.Add(new(name, Run(codeBinder, LanguageMessages.LibraryKind, name, library.Parse)));
        }

        return newLibraries;
    }

    private static void RunLibraries(CodeBinder codeBinder, IReadOnlyList<LibraryLoader> loaders)
    {
        foreach (LibraryLoader loader in loaders)
        {
            Run(codeBinder, LanguageMessages.LibraryKind, loader.Name, loader.Read);
        }
    }

    // A failure that names its library already is passed on.
    private static T Run<T>(CodeBinder codeBinder, string kind, string name, Func<T> step)
    {
        try
        {
            return step();
        }
        catch (Exception exception) when (!codeBinder.LibraryFailures.Contains(exception))
        {
            throw BuilderErrors.CreateRefusedException(
                JavaScriptExpressionLanguage.LanguageName,
                kind,
                name,
                exception);
        }
    }
}
