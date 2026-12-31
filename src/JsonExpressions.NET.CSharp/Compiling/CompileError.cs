using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// Why some text does not compile. It is a value, not an exception, so that it can be cached like any other result.
/// </summary>
internal sealed record CompileError(string Message)
{
    // For the errors that are not the compiler's.
    private const string GeneralId = "Error";

    /// <summary>
    /// Gets the position in the text, or <see langword="null"/> when the error has none.
    /// </summary>
    public LinePosition? Position { get; private init; }

    /// <summary>
    /// Gives the first error of some diagnostics, or <see langword="null"/> when there is none.
    /// </summary>
    public static CompileError? FromFirst(
        IEnumerable<Diagnostic> diagnostics,
        Func<Diagnostic, LinePosition?>? findPosition = null)
    {
        Diagnostic? error = diagnostics.FirstOrDefault(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error);

        if (error is null)
        {
            return null;
        }

        string message = GeneratedSource.HideGeneratedNames(error.GetMessage(CultureInfo.InvariantCulture));

        return (findPosition ?? FindPosition)(error) is { } position
            ? At(position, message, error.Id)
            : new CompileError($"{error.Id}: {message}");
    }

    /// <summary>
    /// Creates an error at the start of a node in the generated code around some text.
    /// </summary>
    public static CompileError At(SyntaxNode node, string message, string id = GeneralId)
    {
        return At(node.GetLocation().GetMappedLineSpan().StartLinePosition, message, id);
    }

    public static CompileError At(LinePosition position, string message, string id = GeneralId)
    {
        string text = string.Create(
            CultureInfo.InvariantCulture,
            $"{id} at {position.Line + 1}:{position.Character + 1}: {message}");

        return new CompileError(text)
        {
            Position = position,
        };
    }

    public InvalidOperationException ToException()
    {
        return new InvalidOperationException(Message);
    }

    // Code before the first #line directive or after a #line hidden is not of the text, and has no position in it.
    private static LinePosition? FindPosition(Diagnostic error)
    {
        Location location = error.Location;

        return location.SourceTree?.GetLineVisibility(location.SourceSpan.Start) == LineVisibility.Visible
            ? location.GetMappedLineSpan().StartLinePosition
            : null;
    }
}
