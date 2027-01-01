using System.Diagnostics;
using JsonExpressions.NET.CSharp.Compiling;

namespace JsonExpressions.NET.CSharp.Expressions;

/// <summary>
/// An expression that is ready to run, or the error that prevents it.
/// </summary>
internal sealed record CompiledExpression(
    Func<JsonExpressionValue?[], Delegate[], object?> Run,
    IReadOnlyList<string> VariableNames)
{
    public CompileError? Error { get; init; }

    public static CompiledExpression CreateFailed(CompileError compileError)
    {
        return new CompiledExpression((_, _) => throw new UnreachableException(), VariableNames: [])
        {
            Error = compileError,
        };
    }
}
