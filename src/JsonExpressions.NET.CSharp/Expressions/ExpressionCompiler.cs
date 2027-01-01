using System.Collections.Immutable;
using JsonExpressions.NET.CSharp.Compiling;
using JsonExpressions.NET.CSharp.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace JsonExpressions.NET.CSharp.Expressions;

/// <summary>
/// Compiles an expression to a method, whose body it is. The variables it reads are fields of the method's class, so a
/// local of the expression can have the same name.
/// </summary>
internal static class ExpressionCompiler
{
    private const string RunMethod = $"{SourceNames.GeneratedPrefix}Run";

    /// <exception cref="OperationCanceledException">The token was cancelled.</exception>
    public static CompiledExpression Compile(
        ParsedExpression parsedExpression,
        IReadOnlyList<string> variableNames,
        CompiledCode compiledCode,
        CancellationToken cancellationToken)
    {
        if (parsedExpression.Error is not null)
        {
            return CompiledExpression.CreateFailed(parsedExpression.Error);
        }

        return CompileThread.Run(() => CompileOnThisThread(
            parsedExpression,
            variableNames,
            compiledCode,
            cancellationToken));
    }

    private static CompiledExpression CompileOnThisThread(
        ParsedExpression parsedExpression,
        IReadOnlyList<string> variableNames,
        CompiledCode compiledCode,
        CancellationToken cancellationToken)
    {
        SyntaxTree file = CompilationFactory.Parse(
            CreateSource(parsedExpression, variableNames, compiledCode),
            cancellationToken);
        CSharpCompilation compilation = CompilationFactory.Create(
            SourceNames.ExpressionAssemblyName,
            [
                CompilationFactory.Parse(
                    GeneratedSource.CreateProperties(parsedExpression.PropertyNames),
                    cancellationToken),
                file,
            ],
            compiledCode.Scope,
            compiledCode.Libraries.Assemblies,
            compiledCode.Functions.References);
        CompileError? compileError = ObjectMembers.FindUse(
            compilation.GetSemanticModel(file),
            parsedExpression.Identifiers,
            file.GetRoot(cancellationToken),
            cancellationToken);

        if (compileError is not null)
        {
            return CompiledExpression.CreateFailed(compileError);
        }

        (byte[]? image, ImmutableArray<Diagnostic> diagnostics) = CompilationFactory.Emit(
            compilation,
            cancellationToken);

        if (image is null)
        {
            return CompiledExpression.CreateFailed(CompileError.FromFirst(diagnostics)!);
        }

        Func<JsonExpressionValue?[], Delegate[], object?> run = AssemblyLoader
            .Load(image, compiledCode.Functions.Assemblies)
            .GetType($"{SourceNames.CodeNamespace}.{SourceNames.ExpressionClass}", throwOnError: true)!
            .GetMethod(RunMethod)!
            .CreateDelegate<Func<JsonExpressionValue?[], Delegate[], object?>>();

        return new CompiledExpression(run, variableNames);
    }

    // The text has lines of its own, so that positions in errors are those of the text, and it can end with a comment.
    // An error in the hidden code after it gets no position.
    private static string CreateSource(
        ParsedExpression parsedExpression,
        IReadOnlyList<string> variableNames,
        CompiledCode compiledCode)
    {
        const string variables = $"{SourceNames.GeneratedPrefix}variables";
        IEnumerable<string> fields = variableNames.Select(
            name => $"private {SourceNames.JsonExpressionValueType} @{name};");
        IEnumerable<string> values = variableNames.Select((name, index) => $"@{name} = {variables}[{index}],");

        // The functions are members of the class itself, so a function comes before a type with the same name.
        string baseClass = compiledCode.Functions.ClassName is { } functionClass
            ? $" : {functionClass}({SourceNames.Delegates})"
            : string.Empty;

        // One expression is what the method returns. Statements return it themselves.
        string beforeText = parsedExpression.HasStatements ? string.Empty : "return";
        string afterText = parsedExpression.HasStatements ? string.Empty : ";";

        return GeneratedSource.CreateFile(
            compiledCode.Scope,
            compiledCode.Libraries.Directives,
            $$"""
            internal sealed class {{SourceNames.ExpressionClass}}(
                global::System.Delegate[] {{SourceNames.Delegates}}){{baseClass}}
            {
                {{string.Concat(fields)}}

                public static object {{RunMethod}}(
                    {{SourceNames.JsonExpressionValueType}}[] {{variables}},
                    global::System.Delegate[] {{SourceNames.Delegates}})
                {
                    return new {{SourceNames.ExpressionClass}}({{SourceNames.Delegates}}) { {{string.Concat(values)}} }
                        .{{SourceNames.ExpressionMethod}}();
                }

                private object {{SourceNames.ExpressionMethod}}()
                {
                    {{beforeText}}
            #line 1
            {{parsedExpression.Text}}
            #line hidden
                    {{afterText}}
                }
            }
            """);
    }
}
