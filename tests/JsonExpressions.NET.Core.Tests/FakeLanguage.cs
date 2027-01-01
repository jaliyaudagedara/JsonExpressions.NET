using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

internal sealed class FakeLanguage : IExpressionLanguage
{
    private readonly Func<string, JsonNode?>? _results;
    private readonly Exception? _exception;
    private readonly int? _blockOnCall;

    public FakeLanguage(
        Func<string, JsonNode?>? results = null,
        Exception? exception = null,
        int? blockOnCall = null,
        string? name = "Fake")
    {
        // A language that breaks the contract may return null here.
        Name = name!;
        _results = results;
        _exception = exception;
        _blockOnCall = blockOnCall;
    }

    public string Name { get; }

    public List<string> Calls { get; } = [];

    public ExpressionContext? LastContext { get; private set; }

    public JsonNode? Evaluate(
        string expression,
        ExpressionContext expressionContext,
        CancellationToken cancellationToken)
    {
        Calls.Add(expression);
        LastContext = expressionContext;

        if (Calls.Count == _blockOnCall)
        {
            // With a limit, so that a token that is never cancelled fails the test instead of blocking it.
            cancellationToken.WaitHandle.WaitOne(TimeSpan.FromSeconds(30));
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (_exception is not null)
        {
            throw _exception;
        }

        return _results is null ? JsonValue.Create($"<{expression}>") : _results(expression);
    }
}
