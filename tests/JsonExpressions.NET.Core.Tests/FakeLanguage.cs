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

    public IReadOnlySet<string>? LastVariableNames { get; private set; }

    public JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken)
    {
        LastContext = context;

        return Run(expression, cancellationToken);
    }

    public void Validate(string expression, IReadOnlySet<string> variableNames, CancellationToken cancellationToken)
    {
        LastVariableNames = variableNames;
        Run(expression, cancellationToken);
    }

    // Both fail in the same way.
    private JsonNode? Run(string expression, CancellationToken cancellationToken)
    {
        Calls.Add(expression);

        if (Calls.Count == _blockOnCall)
        {
            cancellationToken.WaitHandle.WaitOne();
            cancellationToken.ThrowIfCancellationRequested();
        }

        if (_exception is not null)
        {
            throw _exception;
        }

        return _results is null ? JsonValue.Create($"<{expression}>") : _results(expression);
    }
}
