using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

/// <summary>
/// Code of the language, pasted between <c>${{</c> and <c>}}</c> as it is. The class of each language has the theories,
/// because it has the snippets.
/// </summary>
public abstract partial class LanguageFacts<TLibrary>
{
    private static readonly JsonSerializerOptions _relaxed = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonSerializerOptions _indented = new()
    {
        WriteIndented = true,
    };

    // Each string is valid JSON, so a marker never ends in a later string, and no property disappears.
    [Theory]
    [InlineData("""["${{ 1 +", "+ 2 }}"]""", "$[0]")]
    [InlineData("""{"name":"${{ '","role":"user","bio":"' }}"}""", "$.name")]
    [InlineData("""{"name":"${{ 1 /*","role":"user","bio":"*/ }}"}""", "$.name")]
    [InlineData("""{ "a": "${{ text ", "b": "${{ 1 }}" }""", "$.a")]
    [InlineData("""{ "a": "${{ \"x }}" }""", "$.a")]
    public void EvaluateJson_ValidJsonWithMarkerWithoutAnEnd_IsAnErrorOfThatString(string json, string expectedPath)
    {
        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => EvaluateJson(json, SnippetContext.Create()));

        Assert.Equal(expectedPath, exception.Path);
        Assert.Null(exception.Language);
        Assert.Equal(
            $"The value at '{expectedPath}' has invalid expression syntax. The '${{{{' marker at index 0 has no "
            + "'}}' that ends it. Check its code for a brace or quote that is not closed: a '}}' inside { }, in a text "
            + "or in a comment does not count.",
            exception.Message);
    }

    [Fact]
    public void FindExpressionEnd_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Build(NoCode).FindExpressionEnd(null!));
    }

    /// <summary>
    /// Checks that the marker of some code ends after it. The evaluator can give the language a copy that stops
    /// anywhere, also inside a text or between the two braces: then the end is the same, or there is none yet.
    /// </summary>
    protected void AssertEndIsFound(string code)
    {
        IExpressionLanguage language = Build(NoCode);
        string text = " " + code + "\n}}\", \"next\": \"${{ 'a' }}\" }}";
        int expectedEnd = code.Length + 2;

        Assert.Equal(expectedEnd, language.FindExpressionEnd(text));

        for (int length = 0; length < text.Length; length++)
        {
            int end = language.FindExpressionEnd(text[..length]);

            Assert.True(end == -1 || end == expectedEnd, $"Cut at {length}: {end}, not {expectedEnd}.");
        }
    }

    /// <summary>
    /// Checks that code gives what the language gives for it alone: typed into JSON text on one line and on several,
    /// saved as JSON by a program, and in a node. Another marker, typed with a plain quote, changes nothing.
    /// </summary>
    /// <param name="code">The code, without its marker.</param>
    /// <param name="followsJsonOnOneLine">
    /// Whether the code, typed on one line, is valid JSON that stands for other code, which then runs.
    /// </param>
    protected void AssertSameHoweverWrittenOrSaved(string code, bool followsJsonOnOneLine = false)
    {
        IExpressionLanguage language = Build(NoCode);
        JsonExpressionEvaluator evaluator = new(language);
        ExpressionContext expressionContext = SnippetContext.Create();
        string alone = ToJson(language.Evaluate(code, expressionContext, TestToken));
        List<string> expected = [];
        List<string> actual = [];

        void Add(string way, string expectedJson, Func<JsonNode?> evaluate)
        {
            expected.Add($"{way}: {expectedJson}");
            actual.Add($"{way}: {EvaluateOrGetError(evaluate)}");
        }

        void AddJson(string way, string json, string expectedJson)
        {
            Add(
                $"{way}: {json}",
                expectedJson,
                () => evaluator.EvaluateJson(json, expressionContext, TestToken)?["x"]);

            // A comment that nothing ends before the }} goes on into the other marker.
            if (json.Contains("// count }}", StringComparison.Ordinal))
            {
                return;
            }

            string besideTyped = json.TrimEnd()[..^1] + ", \"y\": \"${{ \"y\" }}\" }";

            Add(
                $"{way}: {besideTyped}",
                expectedJson,
                () => evaluator.EvaluateJson(besideTyped, expressionContext, TestToken)?["x"]);
        }

        void AddEveryWay(string lines, string value, string typed)
        {
            JsonObject document = new()
            {
                ["x"] = value,
            };

            string typedJson = "{ \"x\": \"" + value + "\" }";

            AddJson($"typed, {lines}", typedJson, typed);
            Add($"string, {lines}", alone, () => evaluator.EvaluateString(value, expressionContext, TestToken));
            Add($"node, {lines}", alone, () => evaluator.EvaluateNode(document, expressionContext, TestToken)?["x"]);

            foreach (JsonSerializerOptions? jsonSerializerOptions in new[] { null, _relaxed, _indented })
            {
                string saved = document.ToJsonString(jsonSerializerOptions);

                AddJson($"saved, {lines}", saved, alone);

                // As programs write it for HTML.
                if (saved.Contains("</", StringComparison.Ordinal))
                {
                    AddJson($"saved for HTML, {lines}", saved.Replace("</", "<\\/", StringComparison.Ordinal), alone);
                }
            }
        }

        if (!code.Contains('\n', StringComparison.Ordinal))
        {
            string value = "${{ " + code + " }}";
            string typed = followsJsonOnOneLine
                ? EvaluateOrGetError(() => evaluator.EvaluateString(ReadAsJson(value), expressionContext, TestToken))
                : alone;

            AddEveryWay("one line", value, typed);
        }

        AddEveryWay("several lines", "${{\n" + code + "\n}}", alone);

        Assert.Equal(expected, actual);
    }

    private static string ReadAsJson(string stringContent)
    {
        return JsonNode.Parse("\"" + stringContent + "\"")!.GetValue<string>();
    }

    private static string EvaluateOrGetError(Func<JsonNode?> evaluate)
    {
        try
        {
            return ToJson(evaluate());
        }
        catch (JsonExpressionException exception)
        {
            // Each way has its own path, so the message is compared without it.
            string message = exception.InnerException?.Message
                ?? exception.Message.Replace($"at '{exception.Path}'", "there", StringComparison.Ordinal);

            return $"{nameof(JsonExpressionException)}: {message}";
        }
        catch (JsonException exception)
        {
            return $"{nameof(JsonException)}: {exception.Message}";
        }
    }
}
