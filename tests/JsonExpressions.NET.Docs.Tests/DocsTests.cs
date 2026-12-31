using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.JavaScript;
using Microsoft.Extensions.DependencyInjection;

namespace JsonExpressions.NET.Docs.Tests;

/// <summary>
/// Fails when a page and the code no longer match.
/// </summary>
public sealed partial class DocsTests
{
    private const string Error = "Error: ";
    private const string Names = """["pen","notebook"]""";

    private static readonly string[] _codeFolders = ["src", "tests"];

    // The pages write a quote and an ampersand as they are, not as \u0027 and \u0026.
    private static readonly JsonSerializerOptions _asOnThePages = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    public static TheoryData<string> Pages => [.. Page.All.Select(page => page.Path)];

    public static TheoryData<string, int> Blocks =>
    [
        .. Page.All.SelectMany(page => page.Blocks
            .Where(block => block.Info == Page.Code)
            .Select(block => (page.Path, block.Line))),
    ];

    public static TheoryData<string, int, string, string, string> Examples =>
    [
        .. Page.All.SelectMany(page => PageExamples.Of(page).Examples
            .Select(example => (page.Path, example.Line, example.Language, example.Text, example.Result))
            .Distinct()),
    ];

    public static TheoryData<string, int, string> Outputs =>
    [
        .. Page.All.SelectMany(page => PageExamples.Of(page).Outputs
            .Select(output => (page.Path, output.Line, output.Language))),
    ];

    public static TheoryData<string, int, string> Links =>
    [
        .. Page.All.SelectMany(page => page.Lines
            .SelectMany(line => LinkPattern().Matches(CodePattern().Replace(line.Text, string.Empty))
                .Select(link => (page.Path, line.Line, string.Concat(link.Groups.Values.Skip(1)))))
            .Distinct()),
    ];

    [Theory]
    [MemberData(nameof(Blocks))]
    public void Block_OnAPage_Compiles(string page, int line)
    {
        Page read = Page.Get(page);

        IEnumerable<string> errors = PageCode.ErrorsOf(read, read.Blocks.Single(block => block.Line == line));

        Assert.True(!errors.Any(), $"The C# block at {page} line {line} doesn't compile.\n{string.Join('\n', errors)}");
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public async Task Example_WithAResultOnThePage_GivesThatResult(
        string page,
        int line,
        string language,
        string example,
        string result)
    {
        Page read = Page.Get(page);
        string expected = result.StartsWith(Error, StringComparison.Ordinal)
            ? result
            : AsOnThePages(JsonNode.Parse(result));
        PageState state = await RunAsync(read, language, line);

        // The variables are those of the example data, and the others that the page passes, such as a tax rate.
        ExpressionContext shop = (await PageCode.RunAsync(read, language)).Context;
        ExpressionContext context = shop.Variables.Aggregate(
            state.Context,
            (current, variable) => current.WithNode(variable.Key, variable.Value));
        string actual;

        try
        {
            // An example that starts with a quote or a brace is JSON text. Any other one is a string value.
            JsonNode? evaluated = example.StartsWith('"') || example.StartsWith('{')
                ? state.Evaluator.EvaluateJson(example, context, TestContext.Current.CancellationToken)
                : state.Evaluator.EvaluateString(example, context, TestContext.Current.CancellationToken);
            actual = AsOnThePages(evaluated);
        }
        catch (JsonExpressionException exception)
        {
            actual = Error + (exception.InnerException?.Message ?? exception.Message);
        }

        Assert.True(
            expected == actual,
            $"{page} line {line}, {language}: {example}\n  on the page: {expected}\n  real:        {actual}");
    }

    [Theory]
    [MemberData(nameof(Outputs))]
    public async Task Block_WithItsOutputOnThePage_PrintsThatOutput(string page, int line, string language)
    {
        Page read = Page.Get(page);
        string expected = PageExamples.Of(read).Outputs.First(output => output.Line == line).Text.TrimEnd();

        string actual = (await RunAsync(read, language, line)).Output.ReplaceLineEndings("\n").TrimEnd();

        Assert.True(
            expected == actual,
            $"{page} line {line}, {language}: the C# block above prints\n  on the page:\n{expected}\n"
            + $"  real:\n{actual}");
    }

    [Theory]
    [MemberData(nameof(Pages))]
    public void Page_WithExamples_WritesEveryResultInAWayThatIsChecked(string page)
    {
        List<string> problems = PageExamples.Of(Page.Get(page)).Problems;

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Theory]
    [MemberData(nameof(Links))]
    public void Link_ToAFileOfTheRepository_LeadsToAFileAndAHeading(string page, int line, string link)
    {
        Assert.False(
            link.Contains(' ', StringComparison.Ordinal),
            $"{page} line {line}: write the link ({link}) with its address only, without a title.");

        if (link.StartsWith('['))
        {
            Assert.True(
                Page.Get(page).Lines.Any(other => other.Text.StartsWith($"{link}: ", StringComparison.Ordinal)),
                $"{page} line {line}: the page has no line '{link}: address' for the link {link}.");

            return;
        }

        string[] parts = link.Split('#', 2);
        string file = Path.GetFullPath(Path.Combine(Page.Root, page, parts[0].Length == 0 ? "." : "..", parts[0]));
        string path = Path.GetRelativePath(Page.Root, file).Replace('\\', '/');

        Assert.True(Path.Exists(file), $"{page} line {line}: the link {link} leads to no file of the repository.");

        if (parts.Length > 1 && path.EndsWith(".md", StringComparison.Ordinal))
        {
            HashSet<string> anchors = Page.Get(path).Anchors;
            Assert.True(
                anchors.Contains(parts[1]),
                $"{page} line {line}: the link {link} leads to no heading. {path} has: #{string.Join(", #", anchors)}");
        }
    }

    [Fact]
    public void ClassName_InContributing_IsInTheCode()
    {
        HashSet<string> namesInCode =
        [
            .. _codeFolders
                .SelectMany(folder => Directory.EnumerateFiles(
                    Path.Combine(Page.Root, folder),
                    "*.cs*",
                    SearchOption.AllDirectories))
                .Where(file => !BuildOutputPattern().IsMatch(file))
                .SelectMany(file => WordPattern().Matches(File.ReadAllText(file)).Select(word => word.Value)),
        ];
        IEnumerable<string> names = Page.Get("CONTRIBUTING.md").Lines
            .SelectMany(line => ClassNamePattern().Matches(line.Text).Select(name => name.Groups[1].Value));

        Assert.NotEmpty(names);
        Assert.Empty(names.Except(namesInCode));
    }

    [Fact]
    public void AddJavaScriptExpressionsAndAddCSharpExpressions_OneServiceProvider_GivesTheEvaluatorOfEachLanguage()
    {
        ServiceCollection services = new();
        services.AddJavaScriptExpressions();
        services.AddCSharpExpressions();
        using ServiceProvider provider = services.BuildServiceProvider(validateScopes: true);
        ExpressionContext expressionContext = new ExpressionContext()
            .WithJson("order", """{ "items": [{ "name": "pen" }, { "name": "notebook" }] }""");

        JsonNode? javaScript = provider
            .GetRequiredService<JsonExpressionEvaluator<JavaScriptExpressionLanguage>>()
            .EvaluateString(
                "${{ order.items.map(item => item.name) }}",
                expressionContext,
                TestContext.Current.CancellationToken);
        JsonNode? csharp = provider
            .GetRequiredService<JsonExpressionEvaluator<CSharpExpressionLanguage>>()
            .EvaluateString(
                "${{ order.items.Select(item => item.name) }}",
                expressionContext,
                TestContext.Current.CancellationToken);

        Assert.Equal(Names, javaScript?.ToJsonString());
        Assert.Equal(Names, csharp?.ToJsonString());
        Assert.Throws<InvalidOperationException>(provider.GetRequiredService<JsonExpressionEvaluator>);
    }

    private static string AsOnThePages(JsonNode? node)
    {
        return node?.ToJsonString(_asOnThePages) ?? "null";
    }

    // The repository doesn't have the JavaScript libraries of the pages. Only a block that reads one skips the test.
    private static async Task<PageState> RunAsync(Page page, string language, int line)
    {
        try
        {
            return await PageCode.RunAsync(page, language, line);
        }
        catch (FileNotFoundException exception)
            when (Path.GetFileName(exception.FileName) is "moment.min.js" or "lodash.min.js")
        {
            Assert.Skip($"Not checked without {Path.GetFileName(exception.FileName)} in {AppContext.BaseDirectory}");

            throw;
        }
    }

    // A name in code marks with at least two words, such as `DocumentWalk`.
    [GeneratedRegex("`([A-Z][a-z]+(?:[A-Z][A-Za-z]*)+)`")]
    private static partial Regex ClassNamePattern();

    [GeneratedRegex(@"[\\/](?:bin|obj)[\\/]")]
    private static partial Regex BuildOutputPattern();

    [GeneratedRegex(@"\w+")]
    private static partial Regex WordPattern();

    [GeneratedRegex("`[^`]*`")]
    private static partial Regex CodePattern();

    // A link in the text, its address at the end of the page, or the name of such an address. A link to another
    // site is not opened.
    [GeneratedRegex(@"\]\((?![a-z]+:)([^)]*)\)|^\[[^\]]+\]:\s*(?![a-z]+:)(\S+)|\](\[[^\]]+\])")]
    private static partial Regex LinkPattern();
}
