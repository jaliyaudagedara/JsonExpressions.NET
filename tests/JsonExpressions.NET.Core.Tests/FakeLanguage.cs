using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Core.Tests;

internal sealed class FakeLanguage : IExpressionLanguage
{
    private readonly Func<string, JsonNode?>? _results;
    private readonly Exception? _exception;
    private readonly int? _blockOnCall;
    private readonly bool _ignoresCancellation;
    private readonly bool _supportsFunctions;

    public FakeLanguage(
        Func<string, JsonNode?>? results = null,
        Exception? exception = null,
        int? blockOnCall = null,
        bool ignoresCancellation = false,
        bool supportsFunctions = false,
        string? name = "Fake")
    {
        // A language that breaks the contract may return null here.
        Name = name!;
        _results = results;
        _exception = exception;
        _blockOnCall = blockOnCall;
        _ignoresCancellation = ignoresCancellation;
        _supportsFunctions = supportsFunctions;
    }

    public string Name { get; }

    public List<string> Calls { get; } = [];

    public List<ExpressionFunction> CheckedFunctions { get; } = [];

    public ExpressionContext? LastContext { get; private set; }

    public bool SupportsFunction(ExpressionFunction contextFunction)
    {
        CheckedFunctions.Add(contextFunction);

        return _supportsFunctions;
    }

    public JsonNode? Evaluate(string expression, ExpressionContext context, CancellationToken cancellationToken)
    {
        Calls.Add(expression);
        LastContext = context;

        if (Calls.Count == _blockOnCall)
        {
            cancellationToken.WaitHandle.WaitOne();

            if (!_ignoresCancellation)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }
        }

        if (_exception is not null)
        {
            throw _exception;
        }

        return _results is null ? JsonValue.Create($"<{expression}>") : _results(expression);
    }
}
