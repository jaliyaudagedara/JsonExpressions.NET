using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using JsonExpressions.NET.CSharp;
using JsonExpressions.NET.JavaScript;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace JsonExpressions.NET.Docs.Tests;

/// <summary>
/// What a page has after one of its C# blocks ran: the evaluator, the context, and what that block printed.
/// </summary>
internal sealed record PageState(
    PagePreamble Preamble,
    JsonExpressionEvaluator Evaluator,
    ExpressionContext Context,
    string Output);

/// <summary>
/// Compiles the C# blocks of all pages into one assembly, and runs the blocks of a page in their order.
/// </summary>
/// <remarks>
/// A block that starts with a class or a namespace is a file of the reader's app, which the docs pages share.
/// Every other block belongs to a class of its page, which derives from <see cref="PagePreamble"/>: a block that
/// starts with <c>public</c> is a member, and any other one is the body of a method. A page for every language has
/// one class for each language, without the blocks of the other language.
/// </remarks>
internal static partial class PageCode
{
    private const string Keep = "this.order = order; this.customer = customer; this.store = store; "
        + "this.expressionContext = expressionContext; this.language = language; this.evaluator = evaluator; "
        + "this.result = result;";

    // What the implicit usings of an ASP.NET Core project give, and the namespaces that a short block leaves out.
    private static readonly string[] _usings =
    [
        "System",
        "System.Collections.Generic",
        "System.Globalization",
        "System.IO",
        "System.Linq",
        "System.Net.Http",
        "System.Net.Http.Json",
        "System.Reflection",
        "System.Runtime.Loader",
        "System.Text",
        "System.Text.Json",
        "System.Text.Json.Nodes",
        "System.Threading",
        "System.Threading.Tasks",
        "Microsoft.AspNetCore.Builder",
        "Microsoft.AspNetCore.Hosting",
        "Microsoft.AspNetCore.Http",
        "Microsoft.AspNetCore.Routing",
        "Microsoft.Extensions.Configuration",
        "Microsoft.Extensions.DependencyInjection",
        "Microsoft.Extensions.Hosting",
        "Microsoft.Extensions.Logging",
        "JsonExpressions.NET",
        "JsonExpressions.NET.CSharp",
        "JsonExpressions.NET.JavaScript",
    ];

    private static readonly Lazy<(Assembly? Assembly, List<Diagnostic> Errors)> _compiled = new(Compile);
    private static readonly ConcurrentDictionary<(Page Page, string Language, int Count), Lazy<Task<PageState>>>
        _states = new();

    /// <summary>
    /// Gives the compile errors on the lines of a block.
    /// </summary>
    public static IEnumerable<string> ErrorsOf(Page page, Block block)
    {
        return _compiled.Value.Errors
            .Select(error => (Position: error.Location.GetMappedLineSpan(), Error: error))
            .Where(error => !error.Position.Path.EndsWith(".md", StringComparison.Ordinal)
                || (error.Position.Path == page.Path
                    && error.Position.StartLinePosition.Line + 1 >= block.Line
                    && error.Position.StartLinePosition.Line < block.LastLine))
            .Select(error => Describe(error.Error))
            .Distinct();
    }

    /// <summary>
    /// Runs the C# blocks of a page above a line, for one language, and gives what the page has then. Without a block,
    /// that is the evaluator of the language and the example data.
    /// </summary>
    public static Task<PageState> RunAsync(Page page, string language, int line = 0)
    {
        return AfterAsync(page, language, Methods(page, language).Count(block => block.Line < line));
    }

    private static Task<PageState> AfterAsync(Page page, string language, int count)
    {
        return _states.GetOrAdd(
            (page, language, count),
            static key => new Lazy<Task<PageState>>(() => key.Count == 0
                ? Task.FromResult(Start(key.Page, key.Language))
                : RunLastAsync(key.Page, key.Language, key.Count))).Value;
    }

    private static async Task<PageState> RunLastAsync(Page page, string language, int count)
    {
        PageState before = await AfterAsync(page, language, count - 1);
        PagePreamble preamble = before.Preamble;
        MethodInfo method = preamble.GetType().GetMethod(MethodName(Methods(page, language)[count - 1]))!;
        IExpressionLanguage languageBefore = preamble.ExpressionLanguage;
        preamble.Console.GetStringBuilder().Clear();

        await (Task)method.Invoke(preamble, null)!;

        // A block that only builds a language means the evaluator of that language.
        bool hasNewLanguage = !ReferenceEquals(preamble.ExpressionLanguage, languageBefore);

        if (hasNewLanguage && ReferenceEquals(preamble.evaluator, before.Evaluator))
        {
            preamble.evaluator = new JsonExpressionEvaluator(preamble.ExpressionLanguage);
        }

        return new PageState(preamble, preamble.evaluator, preamble.expressionContext, preamble.Console.ToString());
    }

    private static PageState Start(Page page, string language)
    {
        (Assembly? assembly, List<Diagnostic> errors) = _compiled.Value;
        IEnumerable<string> ofPage = errors
            .Select(Describe)
            .Where(error => error.StartsWith(page.Path, StringComparison.Ordinal))
            .Distinct();
        Type type = assembly?.GetType(ClassName(page, language))
            ?? throw new InvalidOperationException(
                $"The examples of {page.Path} can't run before its C# blocks compile.\n{string.Join('\n', ofPage)}");
        PagePreamble preamble = (PagePreamble)Activator.CreateInstance(type)!;
        preamble.shopJson = Page.Get("docs/example-data.md").Blocks.First(block => block.Info == "json").Text;
        JsonNode? shop = JsonNode.Parse(preamble.shopJson);
        preamble.order = shop?["order"];
        preamble.customer = shop?["customer"];
        preamble.store = shop?["store"];
        preamble.expressionContext = new ExpressionContext()
            .WithNode(nameof(preamble.order), preamble.order)
            .WithNode(nameof(preamble.customer), preamble.customer)
            .WithNode(nameof(preamble.store), preamble.store);
        preamble.ExpressionLanguage = language == Page.JavaScript
            ? new JavaScriptExpressionLanguage()
            : new CSharpExpressionLanguage();
        preamble.evaluator = new JsonExpressionEvaluator(preamble.ExpressionLanguage);

        return new PageState(preamble, preamble.evaluator, preamble.expressionContext, string.Empty);
    }

    private static (Assembly? Assembly, List<Diagnostic> Errors) Compile()
    {
        List<string> files = [];
        StringBuilder globalUsings = new();

        foreach (Page page in Page.All)
        {
            IEnumerable<Block> appFiles = page.Blocks.Where(block => block.Info == Page.Code && IsAppFile(page, block));
            files.AddRange(appFiles.Select(block => $"{LineDirective(page, block.Line)}{block.Text}"));
            files.AddRange(Page.LanguagesOf(page.Language).Select(language => ClassOf(page, language)));
        }

        IEnumerable<string> namespaces = files
            .SelectMany(file => NamespacePattern().Matches(file))
            .Select(found => found.Groups[1].Value);

        IEnumerable<string> names = _usings
            .Concat(namespaces)
            .Distinct();
        foreach (string name in names)
        {
            globalUsings.Append(CultureInfo.InvariantCulture, $"global using {name};\n");
        }

        string[] references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator);
        CSharpCompilation compilation = CSharpCompilation.Create(
            "DocsPages",
            files
                .Prepend(globalUsings.ToString())
                .Select(file => CSharpSyntaxTree.ParseText(file)),
            references.Select(reference => MetadataReference.CreateFromFile(reference)),
            new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        List<Diagnostic> errors = [];

        // A page whose blocks don't compile is left out, so that the examples of the other pages still run.
        while (true)
        {
            using MemoryStream image = new();
            List<Diagnostic> found =
            [
                .. compilation.Emit(image).Diagnostics.Where(found => found.Severity == DiagnosticSeverity.Error),
            ];
            List<SyntaxTree> broken =
            [
                .. found
                    .Select(error => error.Location.SourceTree)
                    .OfType<SyntaxTree>(),
            ];
            errors.AddRange(found);
            image.Position = 0;

            if (found.Count == 0 || broken.Count == 0)
            {
                return (found.Count == 0 ? AssemblyLoadContext.Default.LoadFromStream(image) : null, errors);
            }

            compilation = compilation.RemoveSyntaxTrees(broken.Distinct());
        }
    }

    private static string ClassOf(Page page, string language)
    {
        StringBuilder usings = new();
        StringBuilder members = new();

        foreach (Block block in page.Blocks.Where(block => block.Info == Page.Code && !IsAppFile(page, block)))
        {
            if (block.Language is not null && block.Language != language)
            {
                continue;
            }

            Match leading = LeadingUsingsPattern().Match(block.Text);
            string code = LineDirective(page, block.Line + leading.Value.Count(character => character == '\n'))
                + block.Text[leading.Length..];
            usings.Append(LineDirective(page, block.Line)).Append(leading.Value);

            // After its statements, a method keeps the variables that the blocks after it can use.
            members.Append(IsMethod(block)
                ? $"public async Task {MethodName(block)}()\n{{\n{code}\n"
                    + $"{LineDirective(page, block.LastLine)};{Keep}\n}}\n"
                : $"{code}\n#line default\n");
        }

        string type = language == Page.JavaScript
            ? nameof(JavaScriptExpressionLanguage)
            : nameof(CSharpExpressionLanguage);

        return $"{usings}\n#line default\npublic sealed class {ClassName(page, language)} : "
            + $"{typeof(PagePreamble).FullName}<{type}>\n{{\n{members}}}\n";
    }

    private static List<Block> Methods(Page page, string language)
    {
        return
        [
            .. page.Blocks
                .Where(block => block.Info == Page.Code && IsMethod(block))
                .Where(block => block.Language is null || block.Language == language),
        ];
    }

    // The README stands alone, so its classes are members of its own page class, and a docs page can have the same.
    private static bool IsAppFile(Page page, Block block)
    {
        return page.Path != "README.md" && IsFile(block);
    }

    private static bool IsFile(Block block)
    {
        return FilePattern().IsMatch(block.Text[LeadingUsingsPattern().Match(block.Text).Length..]);
    }

    private static bool IsMethod(Block block)
    {
        return !IsFile(block) && !MemberPattern().IsMatch(block.Text);
    }

    private static string ClassName(Page page, string language)
    {
        return $"Page{Page.All.ToList().IndexOf(page)}{(language == Page.JavaScript ? "JavaScript" : "CSharp")}";
    }

    private static string MethodName(Block block)
    {
        return $"Line{block.Line}";
    }

    private static string LineDirective(Page page, int line)
    {
        return $"#line {line} \"{page.Path}\"\n";
    }

    private static string Describe(Diagnostic error)
    {
        FileLinePositionSpan position = error.Location.GetMappedLineSpan();

        return $"{position.Path} line {position.StartLinePosition.Line + 1}: {error.Id} "
            + error.GetMessage(CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"\A(?:[ \t]*(?:using [\w.]+;)?[ \t]*(?://[^\n]*)?\n)*")]
    private static partial Regex LeadingUsingsPattern();

    [GeneratedRegex(
        @"\A(?:\z|using |namespace |(?:(?:public|internal|static|sealed|abstract|partial) )*"
        + "(?:class|record|struct|interface|enum) )")]
    private static partial Regex FilePattern();

    [GeneratedRegex(@"\A(?:public|private|internal|protected|static) ")]
    private static partial Regex MemberPattern();

    [GeneratedRegex(@"^namespace ([\w.]+)", RegexOptions.Multiline)]
    private static partial Regex NamespacePattern();
}
