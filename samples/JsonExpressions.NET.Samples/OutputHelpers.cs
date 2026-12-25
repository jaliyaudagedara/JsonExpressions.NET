using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Samples;

internal static class OutputHelpers
{
    private static readonly JsonSerializerOptions _indented = new()
    {
        WriteIndented = true,
        IndentSize = 4,
    };

    public static void Heading(string heading)
    {
        Console.WriteLine();
        Console.WriteLine($"== {heading} ==");
    }

    public static void Print(JsonNode? result)
    {
        Console.WriteLine(result?.ToJsonString(_indented) ?? "null");
    }
}
