using System.Text.Json.Nodes;

namespace JsonExpressions.NET.Tests;

/// <summary>
/// Threads for tests, such as many that evaluate the same document at the same time.
/// </summary>
internal static class Workers
{
    public const int Count = 16;

    private const int Rounds = 25;

    // A parsed document creates its nodes on first read, so only a freshly parsed one can race.
    public static void ForEach(string documentJson, Action<JsonNode, ExpressionContext> evaluate)
    {
        ParallelOptions parallelOptions = new()
        {
            CancellationToken = TestContext.Current.CancellationToken,
            MaxDegreeOfParallelism = Count,
        };

        for (int round = 0; round < Rounds; round++)
        {
            JsonNode document = JsonNode.Parse(documentJson)!;
            ExpressionContext expressionContext = TestShop.CreateContext();

            Parallel.For(0, Count, parallelOptions, _ => evaluate(document, expressionContext));
        }
    }

    // Runs the action on a thread with a stack of the size, and gives what the action threw.
    public static Exception? RunWithStack(int stackSize, Action action)
    {
        Exception? exception = null;
        Thread thread = new(() => exception = Record.Exception(action), stackSize);
        thread.Start();
        thread.Join();

        return exception;
    }

    // Not a thread pool, which can wait before it starts more threads.
    public static Task<T> StartThread<T>(Func<T> function)
    {
        return Task.Factory.StartNew(
            function,
            TestContext.Current.CancellationToken,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default);
    }
}
