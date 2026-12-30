using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Logging;

namespace JsonExpressions.NET.Docs.Tests;

// The names are the ones that the pages use, so they don't follow the naming rules.
#pragma warning disable IDE1006, CA1051, CA2227

/// <summary>
/// What the C# blocks of a page can use without declaring it. Each block of statements is a method of a class that
/// derives from this one, and a variable that a block declares under one of these names is kept for the blocks after
/// it.
/// </summary>
public abstract class PagePreamble
{
    public string shopJson = null!;
    public JsonNode? order;
    public JsonNode? customer;
    public JsonNode? store;
    public ExpressionContext expressionContext = null!;
    public JsonExpressionEvaluator evaluator = null!;
    public JsonNode? result;

    // The check has no value for these, so a block that uses them is compiled, but can't run.
    public string json = null!;
    public string documentJson = null!;
    public string[] args = null!;
    public HttpClient httpClient = null!;
    public ILogger logger = null!;
    public WebApplicationBuilder builder = null!;
    public WebApplication app = null!;

    /// <summary>
    /// Takes what a block prints, in place of the console, so that pages can run at the same time.
    /// </summary>
    public StringWriter Console { get; } = new();

    public abstract IExpressionLanguage ExpressionLanguage { get; set; }
}

/// <summary>
/// The preamble of a page that is read for one language, which is what <c>language</c> is on that page.
/// </summary>
public abstract class PagePreamble<TLanguage> : PagePreamble
    where TLanguage : IExpressionLanguage
{
    public TLanguage language = default!;

    public override IExpressionLanguage ExpressionLanguage
    {
        get => language;
        set => language = (TLanguage)value;
    }
}
