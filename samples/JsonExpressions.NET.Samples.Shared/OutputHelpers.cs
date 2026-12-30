using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Samples.Shared;

/// <summary>
/// Prints what a sample shows.
/// </summary>
public static class OutputHelpers
{
    private static readonly JsonSerializerOptions _indented = new()
    {
        WriteIndented = true,
        IndentSize = 4,
    };

    /// <summary>
    /// Prints a heading.
    /// </summary>
    public static void Heading(string heading)
    {
        Console.WriteLine();
        Console.WriteLine($"== {heading} ==");
    }

    /// <summary>
    /// Prints a result as indented JSON.
    /// </summary>
    public static void Print(JsonNode? result)
    {
        Console.WriteLine(result?.ToJsonString(_indented) ?? "null");
    }

    /// <summary>
    /// Prints where an expression failed, and the cause.
    /// </summary>
    public static void Print(JsonExpressionException exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        Console.WriteLine($"Path: {exception.Path}");
        Console.WriteLine($"Expression: {exception.Expression}");
        Console.WriteLine($"Inner exception: {exception.InnerException?.GetType().Name}");
        Console.WriteLine($"Cause: {exception.InnerException?.Message}");
    }
}
