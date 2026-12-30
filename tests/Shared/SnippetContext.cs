namespace JsonExpressions.NET.Tests;

/// <summary>
/// The variables that the snippets of each language read.
/// </summary>
internal static class SnippetContext
{
    public static ExpressionContext Create()
    {
        return new ExpressionContext()
            .WithString("text", "a1 \"b22\"\nc")
            .WithString("path", @"C:\temp\new")
            .WithString("name", "John Doe's")
            .WithJson(
                "customers",
                """
                [
                    {
                        "firstName": "John",
                        "lastName": "Doe"
                    },
                    {
                        "firstName": "Jane",
                        "lastName": "Doe"
                    }
                ]
                """);
    }
}
