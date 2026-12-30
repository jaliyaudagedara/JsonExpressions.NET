using JsonExpressions.NET.CSharp.Compiling;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace JsonExpressions.NET.CSharp.Parsing;

/// <summary>
/// Finds the <c>}}</c> that ends an expression, as C# reads its texts, comments and braces.
/// </summary>
internal static class ExpressionEnd
{
    /// <returns>The index of the <c>}}</c>, or -1 when there is none before the code ends or can't be read.</returns>
    public static int Find(string code)
    {
        int depth = 0;

        foreach (SyntaxToken token in SyntaxFactory.ParseTokens(code, options: CompilationFactory.ParseOptions))
        {
            if (token.ContainsDiagnostics || token.IsKind(SyntaxKind.EndOfFileToken))
            {
                break;
            }

            if (token.IsKind(SyntaxKind.OpenBraceToken))
            {
                depth++;
            }
            else if (token.IsKind(SyntaxKind.CloseBraceToken))
            {
                if (depth == 0)
                {
                    return code.AsSpan(token.Span.End).StartsWith('}') ? token.SpanStart : -1;
                }

                depth--;
            }
        }

        return -1;
    }
}
