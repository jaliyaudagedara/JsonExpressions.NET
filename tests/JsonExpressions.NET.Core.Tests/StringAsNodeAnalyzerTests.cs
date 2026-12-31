using System.Collections.Immutable;
using System.Globalization;
using JsonExpressions.NET.Analyzers;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace JsonExpressions.NET.Core.Tests;

public sealed class StringAsNodeAnalyzerTests
{
    private const string ContextMessage =
        "A string can be JSON or plain text. Use WithJson for JSON text, or WithString for plain text.";

    private const string EvaluatorMessage =
        "A string can be JSON or plain text. Use EvaluateJson for JSON text, or EvaluateString for plain text.";

    private const string ValidationMessage =
        "A string can be JSON or plain text. Use ValidateJson for JSON text, or ValidateString for plain text.";

    private static readonly MetadataReference[] _references =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    [Theory]
    [InlineData("""context.WithNode("customer", "{}");""", "\"{}\"", ContextMessage)]
    [InlineData("""context.WithNode("customer", text);""", "text", ContextMessage)]
    [InlineData("""context.WithNode(node: text, name: "customer");""", "text", ContextMessage)]
    [InlineData("""context.WithNode("customer", node ?? text);""", "text", ContextMessage)]
    [InlineData("""context.WithNode("customer", text ?? node);""", "text", ContextMessage)]
    [InlineData("""context.WithNode("customer", (flag ? text : node) ?? node);""", "text", ContextMessage)]
    [InlineData("""context.WithNode("customer", flag ? text : node);""", "text", ContextMessage)]
    [InlineData("""context.WithNode("customer", flag ? node : text);""", "text", ContextMessage)]
    [InlineData("""context.WithNode("customer", flag ? text : new JsonObject());""", "text", ContextMessage)]
    [InlineData("""context.WithNode("customer", flag ? node : (flag ? text : node));""", "text", ContextMessage)]
    [InlineData("""context.WithNode("customer", flag switch { true => text, _ => node });""", "text", ContextMessage)]
    [InlineData("""evaluator.EvaluateNode("{}", context);""", "\"{}\"", EvaluatorMessage)]
    [InlineData("""typedEvaluator.EvaluateNode(text, context);""", "text", EvaluatorMessage)]
    [InlineData("""evaluator.ValidateNode("{}", ["order"]);""", "\"{}\"", ValidationMessage)]
    [InlineData("""typedEvaluator.ValidateNode(text, ["order"]);""", "text", ValidationMessage)]
    [InlineData("""JsonNode json = "{}"; context.WithNode("customer", json);""", "json", ContextMessage)]
    [InlineData("""JsonNode? json = text; context.WithNode("customer", json);""", "json", ContextMessage)]
    [InlineData("""JsonNode json = "{}"; evaluator.EvaluateNode(json, context);""", "json", EvaluatorMessage)]
    [InlineData("""JsonNode json; json = "{}"; context.WithNode("customer", json);""", "json", ContextMessage)]
    [InlineData("""JsonNode json = "{}"; json = text; context.WithNode("customer", json);""", "json", ContextMessage)]
    [InlineData("""JsonNode? json = flag ? text : null; context.WithNode("customer", json);""", "json", ContextMessage)]
    [InlineData("""JsonNode json = "{}"; context.WithNode("customer", json!);""", "json", ContextMessage)]
    [InlineData("""JsonNode json = "{}"; context.WithNode("customer", flag ? json : node);""", "json", ContextMessage)]
    [InlineData("""JsonNode json = "{}"; Action add = () => context.WithNode("customer", json);""", "json", ContextMessage)]
    public async Task Call_WithAStringAsTheNode_IsAnError(string call, string argument, string message)
    {
        Diagnostic diagnostic = Assert.Single(await AnalyzeAsync(call));

        Assert.Equal("JSONEXPR001", diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal(message, diagnostic.GetMessage(CultureInfo.InvariantCulture));
        Assert.Equal(
            argument,
            diagnostic.Location.SourceTree!.ToString().Substring(
                diagnostic.Location.SourceSpan.Start,
                diagnostic.Location.SourceSpan.Length));
    }

    [Theory]
    [InlineData("""context.WithNode("customer", node);""")]
    [InlineData("""context.WithNode("customer", new JsonObject());""")]
    [InlineData("""context.WithNode("customer", null);""")]
    [InlineData("""context.WithNode("customer", JsonValue.Create("John Doe"));""")]
    [InlineData("""context.WithNode("customer", (JsonNode)"John Doe");""")]
    [InlineData("""context.WithNode("taxRate", 0.15);""")]
    [InlineData("""context.WithNode("customer", flag ? node : new JsonObject());""")]
    [InlineData("""context.WithNode("customer", node ?? JsonNode.Parse(flag ? text : "{}"));""")]
    [InlineData("""context.WithJson("customer", "{}").WithString("name", text);""")]
    [InlineData("""evaluator.EvaluateNode(node, context);""")]
    [InlineData("""evaluator.EvaluateNode(null, context);""")]
    [InlineData("""evaluator.ValidateNode(node, ["order"]);""")]
    [InlineData("""evaluator.ValidateJson("{}", ["order"]);""")]
    [InlineData("""evaluator.EvaluateJson("{}", context);""")]
    [InlineData("""new JsonArray().Add("John Doe");""")]
    [InlineData("""WithNode("customer", "{}");""")]
    [InlineData("""new OtherLibrary.ExpressionContext().WithNode("customer", "{}");""")]
    [InlineData("""new OtherLibrary.JsonExpressionEvaluator().EvaluateNode("{}", context);""")]
    [InlineData("""JsonNode name = "John Doe";""")]
    [InlineData("""JsonNode json = JsonNode.Parse("{}")!; context.WithNode("customer", json);""")]
    [InlineData("""JsonNode json = (JsonNode)"John Doe"; context.WithNode("customer", json);""")]
    [InlineData("""JsonNode? json = null; context.WithNode("customer", json);""")]
    [InlineData("""JsonNode? json = null; context.WithNode("customer", json); json = "{}";""")]
    [InlineData("""JsonNode? json = flag ? text : node; context.WithNode("customer", json);""")]
    [InlineData("""JsonNode? json = "{}"; json = node; context.WithNode("customer", json);""")]
    [InlineData("""JsonNode? json = "{}"; json ??= node; context.WithNode("customer", json);""")]
    [InlineData("""JsonNode? json = "{}"; (json, flag) = (node, true); context.WithNode("customer", json);""")]
    [InlineData("""JsonNode? json = "{}"; Replace(ref json); context.WithNode("customer", json);""")]
    [InlineData("""JsonNode? json = "{}"; Read(out json); context.WithNode("customer", json);""")]
    [InlineData("""JsonNode? json = "{}"; ref JsonNode? other = ref json; other = node; context.WithNode("customer", json);""")]
    [InlineData("""Read(out JsonNode? json); context.WithNode("customer", json);""")]
    [InlineData("""foreach (JsonNode? json in new JsonArray()) { context.WithNode("customer", json); }""")]
    [InlineData("""if (node is JsonNode json) { context.WithNode("customer", json); }""")]
    [InlineData("""JsonNode json = "John Doe"; new OtherLibrary.ExpressionContext().WithNode("customer", json);""")]
    public async Task Call_OfAnyOtherKind_IsFine(string call)
    {
        Assert.Empty(await AnalyzeAsync(call));
    }

    // A Razor file becomes generated code.
    [Fact]
    public async Task Call_InGeneratedCode_IsAnError()
    {
        Diagnostic diagnostic = Assert.Single(
            await AnalyzeAsync("""context.WithNode("customer", text);""", "Greeting_razor.g.cs"));

        Assert.Equal("JSONEXPR001", diagnostic.Id);
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string call, string path = "App.cs")
    {
        string source =
            $$"""
            #nullable enable
            using System;
            using System.Text.Json.Nodes;
            using JsonExpressions.NET;

            namespace OtherLibrary
            {
                public sealed class ExpressionContext
                {
                    public void WithNode(string name, JsonNode? node)
                    {
                    }
                }

                public sealed class JsonExpressionEvaluator
                {
                    public void EvaluateNode(JsonNode? node, object context)
                    {
                    }
                }
            }

            public static class App
            {
                public static void Run(
                    ExpressionContext context,
                    JsonExpressionEvaluator evaluator,
                    JsonExpressionEvaluator<IExpressionLanguage> typedEvaluator,
                    JsonNode? node,
                    string text,
                    bool flag)
                {
                    {{call}}
                }

                private static void WithNode(string name, JsonNode? node)
                {
                }

                private static void Replace(ref JsonNode? node)
                {
                    node = new JsonObject();
                }

                private static void Read(out JsonNode? node)
                {
                    node = new JsonObject();
                }
            }
            """;
        CSharpCompilation compilation = CSharpCompilation.Create(
            "App",
            [CSharpSyntaxTree.ParseText(source, path: path, cancellationToken: TestContext.Current.CancellationToken)],
            _references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        Assert.Empty(
            compilation.GetDiagnostics(TestContext.Current.CancellationToken)
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error));

        return await compilation
            .WithAnalyzers([new StringAsNodeAnalyzer()])
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }
}
