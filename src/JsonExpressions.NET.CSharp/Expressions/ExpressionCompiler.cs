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
        ParsedExpression expression,
        IReadOnlyList<string> variableNames,
        CompiledCode code,
        CancellationToken cancellationToken)
    {
        if (expression.Error is not null)
        {
            return CompiledExpression.CreateFailed(expression.Error);
        }

        return CompileThread.Run(() => CompileOnThisThread(expression, variableNames, code, cancellationToken));
    }

    private static CompiledExpression CompileOnThisThread(
        ParsedExpression expression,
        IReadOnlyList<string> variableNames,
        CompiledCode code,
        CancellationToken cancellationToken)
    {
        SyntaxTree file = CompilationFactory.Parse(CreateSource(expression, variableNames, code), cancellationToken);
        CSharpCompilation compilation = CompilationFactory.Create(
            SourceNames.ExpressionAssemblyName,
            [
                CompilationFactory.Parse(
                    GeneratedSource.CreateProperties(expression.PropertyNames),
                    cancellationToken),
                file,
            ],
            code.Scope,
            code.Libraries.Assemblies,
            code.Functions.References);
        CompileError? error = ObjectMembers.FindUse(
            compilation.GetSemanticModel(file),
            expression.Identifiers,
            file.GetRoot(cancellationToken),
            cancellationToken);

        if (error is not null)
        {
            return CompiledExpression.CreateFailed(error);
        }

        (byte[]? image, ImmutableArray<Diagnostic> diagnostics) = CompilationFactory.Emit(
            compilation,
            cancellationToken);

        if (image is null)
        {
            return CompiledExpression.CreateFailed(CompileError.FromFirst(diagnostics)!);
        }

        Func<JsonExpressionValue?[], Delegate[], object?> run = AssemblyLoader
            .Load(image, code.Functions.Assemblies)
            .GetType($"{SourceNames.CodeNamespace}.{SourceNames.ExpressionClass}", throwOnError: true)!
            .GetMethod(RunMethod)!
            .CreateDelegate<Func<JsonExpressionValue?[], Delegate[], object?>>();

        return new CompiledExpression(run, variableNames);
    }

    // The text has lines of its own, so that positions in errors are those of the text, and it can end with a comment.
    // An error in the hidden code after it gets no position.
    private static string CreateSource(
        ParsedExpression expression,
        IReadOnlyList<string> variableNames,
        CompiledCode code)
    {
        const string variables = $"{SourceNames.GeneratedPrefix}variables";
        IEnumerable<string> fields = variableNames.Select(
            name => $"private {SourceNames.JsonExpressionValueType} @{name};");
        IEnumerable<string> values = variableNames.Select((name, index) => $"@{name} = {variables}[{index}],");

        // The functions are members of the class itself, so a function comes before a type with the same name.
        string baseClass = code.Functions.ClassName is { } functionClass
            ? $" : {functionClass}({SourceNames.Delegates})"
            : string.Empty;

        // One expression is what the method returns. Statements return it themselves.
        string beforeText = expression.HasStatements ? string.Empty : "return";
        string afterText = expression.HasStatements ? string.Empty : ";";

        return GeneratedSource.CreateFile(
            code.Scope,
            code.Libraries.Directives,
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
            {{expression.Text}}
            #line hidden
                    {{afterText}}
                }
            }
            """);
    }
}
