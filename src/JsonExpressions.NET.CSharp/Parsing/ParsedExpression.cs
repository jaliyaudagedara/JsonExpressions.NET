using System.Collections.Frozen;
using JsonExpressions.NET.CSharp.Compiling;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace JsonExpressions.NET.CSharp.Parsing;

/// <summary>
/// The text of an expression or of a function, checked to be complete C#: one expression or, for the body of a method,
/// statements.
/// </summary>
internal sealed record ParsedExpression(
    string Text,
    bool HasStatements,
    FrozenSet<string> Identifiers,
    FrozenSet<string> PropertyNames,
    CompileError? Error)
{
    // Roslyn's id for text after the end of the syntax. It gives the start of the syntax as the position.
    private const string UnexpectedTokenId = "CS1073";

    private const string UnexpectedBrace = "Unexpected token '}'";

    // Statements are read inside a method, so their errors are those of the same text in any C# file.
    private const string MethodStart = "class C { object M() {";

    private const string MethodEnd = "\n} }";

    /// <summary>
    /// Reads text as one C# expression.
    /// </summary>
    public static ParsedExpression ParseExpression(string text)
    {
        return Parse(text, ReadExpression);
    }

    /// <summary>
    /// Reads text as the body of a C# method, in either of its forms: one expression, as after <c>=&gt;</c>, or
    /// statements.
    /// </summary>
    public static ParsedExpression ParseMethodBody(string text)
    {
        return Parse(text, ReadMethodBody);
    }

    private static ParsedExpression Parse(string text, Func<string, TextSyntax> read)
    {
        return CompileThread.Run(() => Create(text, read(text)));
    }

    private static ParsedExpression Create(string text, TextSyntax syntax)
    {
        return syntax.Error is null
            ? new ParsedExpression(
                text,
                syntax.Root is BlockSyntax,
                NameFinder.FindIdentifiers(syntax.Root),
                NameFinder.FindPropertyNames(syntax.Root),
                Error: null)
            : CreateFailed(text, syntax.Error);
    }

    private static TextSyntax ReadMethodBody(string text)
    {
        TextSyntax expression = ReadExpression(text);

        if (expression.SyntaxError is null)
        {
            return expression;
        }

        TextSyntax statements = ReadStatements(text);

        // Text that is wrong in both forms is in the one of which C# reads more. Text without a statement, such as
        // a comment alone, is an expression that is missing.
        CompileError? error = statements.SyntaxError;
        bool hasStatements = statements.Root is BlockSyntax { Statements.Count: > 0 }
            && (error is null || error.Position > expression.SyntaxError.Position);

        return hasStatements ? statements : expression;
    }

    private static TextSyntax ReadExpression(string text)
    {
        // On its own, not inside the generated code, which text such as "1); Other(" could leave.
        return Read(
            text,
            text,
            start: 0,
            SyntaxFactory.ParseExpression(text, options: CompilationFactory.ParseOptions));
    }

    private static TextSyntax ReadStatements(string text)
    {
        // The method ends on a line of its own, because the text can end with a comment.
        string source = $"{MethodStart}{text}{MethodEnd}";
        SyntaxNode file = CSharpSyntaxTree.ParseText(source, CompilationFactory.ParseOptions).GetRoot();

        return Read(
            text,
            source,
            start: MethodStart.Length,
            file,
            file.DescendantNodes().OfType<MethodDeclarationSyntax>().FirstOrDefault()?.Body);
    }

    // The text starts at a position in the source. The body is the block of the method that it is in, if any.
    private static TextSyntax Read(string text, string source, int start, SyntaxNode syntax, BlockSyntax? body = null)
    {
        TextLineCollection lines = SourceText.From(text).Lines;

        // Roslyn leaves out what comes after the line on which an expression ends: comments and directives.
        int end = syntax.FullSpan.End;
        SyntaxTree rest = CSharpSyntaxTree.ParseText(source[end..], CompilationFactory.ParseOptions);
        List<(SyntaxTrivia Trivia, int Position)> allTrivia =
        [
            .. syntax.DescendantTrivia().Select(trivia => (trivia, trivia.SpanStart)),
            .. rest.GetRoot().DescendantTrivia().Select(trivia => (trivia, end + trivia.SpanStart)),
        ];

        int skipped = allTrivia.FindIndex(item => item.Trivia.IsKind(SyntaxKind.SkippedTokensTrivia));
        CompileError? syntaxError =
            CompileError.FromFirst(FindErrors(syntax, FindStart), error => FindPosition(FindStart(error)))
            ?? CompileError.FromFirst(
                rest.GetDiagnostics(),
                error => FindPosition(end + error.Location.SourceSpan.Start));

        if (body is { CloseBraceToken: { IsMissing: false } brace } && brace.SpanStart < start + text.Length)
        {
            syntaxError = FindFirst(
                syntaxError,
                CompileError.At(FindPosition(brace.SpanStart), UnexpectedBrace, UnexpectedTokenId));
        }

        return new TextSyntax(
            body ?? syntax,
            syntaxError,
            SyntaxGuard.FindError(syntax, allTrivia, FindPosition) ?? syntaxError);

        // An error for what is missing at the end can be after the text, where the source goes on.
        LinePosition FindPosition(int position)
        {
            return lines.GetLinePosition(Math.Clamp(position - start, 0, text.Length));
        }

        // Roslyn puts the error for the text after an expression at its start.
        int FindStart(Diagnostic error)
        {
            return error.Id == UnexpectedTokenId && skipped >= 0
                ? allTrivia[skipped].Position
                : error.Location.SourceSpan.Start;
        }
    }

    // C# has no error for a } that ends the method, because in a file the text after it is read as the next member.
    private static CompileError FindFirst(CompileError? ofCSharp, CompileError unexpectedBrace)
    {
        return ofCSharp is not null && (ofCSharp.Position is null || ofCSharp.Position <= unexpectedBrace.Position)
            ? ofCSharp
            : unexpectedBrace;
    }

    // Roslyn gives the errors of a node before those of its tokens. An earlier mistake in a token, such as a string
    // that is not closed, goes first.
    private static List<Diagnostic> FindErrors(SyntaxNode syntax, Func<Diagnostic, int> findStart)
    {
        if (!syntax.ContainsDiagnostics)
        {
            return [];
        }

        List<Diagnostic> errors = ReadErrors(syntax.GetDiagnostics());

        if (errors.Count == 0)
        {
            return [.. syntax.DescendantTokens().SelectMany(token => ReadErrors(token.GetDiagnostics()))];
        }

        Diagnostic? ofToken = syntax.DescendantTokens()
            .Where(token => !token.IsMissing)
            .SelectMany(token => ReadErrors(token.GetDiagnostics()))
            .FirstOrDefault();

        return ofToken is not null && findStart(ofToken) < findStart(errors[0]) ? [ofToken, .. errors] : errors;
    }

    // Roslyn throws at an error in text that it skipped after a line break, when that text is read as an expression.
    // The errors before it are still the first ones, and each token has its own.
    private static List<Diagnostic> ReadErrors(IEnumerable<Diagnostic> diagnostics)
    {
        List<Diagnostic> errors = [];
        using IEnumerator<Diagnostic> enumerator = diagnostics.GetEnumerator();
        try
        {
            while (enumerator.MoveNext())
            {
                if (enumerator.Current.Severity == DiagnosticSeverity.Error)
                {
                    errors.Add(enumerator.Current);
                }
            }
        }
        catch (ArgumentOutOfRangeException)
        {
            return errors;
        }

        return errors;
    }

    private static ParsedExpression CreateFailed(string text, CompileError error)
    {
        return new ParsedExpression(text, HasStatements: false, [], [], error);
    }

    // SyntaxError is the first mistake in the syntax. Error is why the text cannot be used, also for another reason.
    private sealed record TextSyntax(SyntaxNode Root, CompileError? SyntaxError, CompileError? Error);
}
