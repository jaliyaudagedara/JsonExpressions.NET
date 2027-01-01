using System.Collections.Frozen;
using JsonExpressions.NET.CSharp.Compiling;
using JsonExpressions.NET.CSharp.Parsing;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace JsonExpressions.NET.CSharp.Functions;

/// <summary>
/// The text of a function in a file of its own, where C# reads it as the lambda it is. So C# finds its return type, and
/// each error has the position in the text.
/// </summary>
internal sealed record FunctionLambda(
    string Name,
    FrozenSet<string> Identifiers,
    ParenthesizedLambdaExpressionSyntax Syntax)
{
    public SyntaxTree File => Syntax.SyntaxTree;

    /// <summary>
    /// Reads a function. Call it on <see cref="CompileThread"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The text is not a lambda with typed parameters.</exception>
    public static FunctionLambda Create(
        string name,
        ParsedExpression parsedExpression,
        string className,
        string directives,
        CompilationScope compilationScope)
    {
        string source = CreateSource(name, parsedExpression.Text, className, directives, compilationScope);
        ExpressionSyntax text = CompilationFactory.Parse(source)
            .GetRoot()
            .DescendantNodes()
            .OfType<EqualsValueClauseSyntax>()
            .First()
            .Value;
        ParenthesizedLambdaExpressionSyntax? lambda = text as ParenthesizedLambdaExpressionSyntax;
        ParameterSyntax? untyped = text is SimpleLambdaExpressionSyntax simple
            ? simple.Parameter
            : lambda?.ParameterList.Parameters.FirstOrDefault(parameter => parameter.Type is null);

        if (untyped is not null)
        {
            string parameter = untyped.Identifier.Text;

            throw FunctionErrors.CreateRefusedException(
                name,
                CompileError.At(
                    untyped,
                    $"The parameter '{parameter}' needs a type, such as "
                    + $"({nameof(JsonExpressionValue)} {parameter}) => {parameter}."));
        }

        if (lambda is null)
        {
            throw FunctionErrors.CreateRefusedException(
                name,
                CompileError.At(
                    text,
                    "The text is not a C# lambda with its parameters in parentheses, such as (decimal value) => "
                    + "value * 2."));
        }

        return new FunctionLambda(name, parsedExpression.Identifiers, lambda);
    }

    /// <summary>
    /// Creates a file with the function as a method. It is made from the parts of the lambda, not from its text, so the
    /// text cannot add anything else to the class.
    /// </summary>
    public SyntaxTree CreateMethodFile(TypeSyntax returnType)
    {
        SyntaxTokenList modifiers = SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PublicKeyword));

        if (Syntax.AsyncKeyword.IsKind(SyntaxKind.AsyncKeyword))
        {
            modifiers = modifiers.Add(SyntaxFactory.Token(SyntaxKind.AsyncKeyword));
        }

        // With an @, because the name of a function can be a C# keyword.
        MethodDeclarationSyntax method = SyntaxFactory
            .MethodDeclaration(returnType, SyntaxFactory.VerbatimIdentifier(default, Name, Name, default))
            .WithAttributeLists(Syntax.AttributeLists)
            .WithModifiers(modifiers)
            .WithParameterList(Syntax.ParameterList);
        method = Syntax.Block is null
            ? method
                .WithExpressionBody(SyntaxFactory.ArrowExpressionClause(Syntax.ExpressionBody!))
                .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken))
            : method.WithBody(Syntax.Block);
        ClassDeclarationSyntax container = Syntax.FirstAncestorOrSelf<ClassDeclarationSyntax>()!;
        SyntaxNode file = File.GetRoot().ReplaceNode(container, container.WithMembers([method]));

        return CSharpSyntaxTree.Create((CSharpSyntaxNode)file, CompilationFactory.ParseOptions);
    }

    // The text has lines of its own, as in ExpressionCompiler, so that positions in errors are those of the text.
    private static string CreateSource(
        string name,
        string text,
        string className,
        string directives,
        CompilationScope compilationScope)
    {
        return GeneratedSource.CreateFile(
            compilationScope,
            directives,
            $$"""
            public partial class {{className}}
            {
                private void {{SourceNames.GeneratedPrefix}}Check_{{name}}()
                {
                    global::System.Delegate {{SourceNames.GeneratedPrefix}}lambda =
            #line 1
            {{text}}
            #line default
                    ;
                }
            }
            """);
    }
}
