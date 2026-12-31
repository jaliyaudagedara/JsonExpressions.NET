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
    private CompileError? Error { get; init; }

    public static CompiledExpression CreateFailed(CompileError error)
    {
        return new CompiledExpression((_, _) => throw new UnreachableException(), VariableNames: [])
        {
            Error = error,
        };
    }

    /// <exception cref="InvalidOperationException">The expression does not compile.</exception>
    public void ThrowIfFailed()
    {
        if (Error is not null)
        {
            throw new InvalidOperationException(Error.Message);
        }
    }
}
