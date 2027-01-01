using System.Collections.Concurrent;
using System.Runtime;
using System.Text.Json.Nodes;
using JsonExpressions.NET.CSharp.Expressions;
using JsonExpressions.NET.CSharp.Parsing;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

public sealed class ExpressionCacheTests
{
    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);

    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public void GetOrAdd_MoreKeysThanItsCapacity_DropsTheLeastRecentlyUsed()
    {
        ExpressionCache<string, string> cache = new(capacity: 2);
        List<string> created = [];

        foreach (string key in new[] { "a", "b", "a", "c", "a", "b" })
        {
            cache.GetOrAdd(key, Create, TestToken);
        }

        Assert.Equal(["a", "b", "c", "b"], created);

        string Create(string key)
        {
            created.Add(key);

            return key;
        }
    }

    [Fact]
    public async Task GetOrAdd_ManyThreadsAskTogether_CreatesOnce()
    {
        ExpressionCache<string, object> cache = new(capacity: 2);
        ConcurrentBag<object> created = [];
        using Barrier barrier = new(Workers.Count);

        object[] values = await Task
            .WhenAll(Enumerable.Range(0, Workers.Count).Select(_ => Workers.StartThread(GetValue)))
            .WaitAsync(_timeout, TestToken);

        object only = Assert.Single(created);
        Assert.All(values, value => Assert.Same(only, value));

        object GetValue()
        {
            barrier.SignalAndWait(TestToken);

            return cache.GetOrAdd("key", Create, TestToken);
        }

        object Create(string key)
        {
            Thread.Sleep(100);
            object value = new();
            created.Add(value);

            return value;
        }
    }

    [Fact]
    public void GetOrAdd_CreateThrows_TriesAgainOnTheNextCall()
    {
        ExpressionCache<string, string> cache = new(capacity: 2);

        Assert.Throws<FormatException>(() => cache.GetOrAdd("key", _ => throw new FormatException(), TestToken));

        Assert.Equal("second", cache.GetOrAdd("key", _ => "second", TestToken));
        Assert.Equal("second", cache.GetOrAdd("key", _ => "third", TestToken));
    }

    [Fact]
    public async Task GetOrAdd_CreateThrowsWhileAnotherThreadWaits_TheOtherThreadCreates()
    {
        ExpressionCache<string, string> cache = new(capacity: 2);
        using ManualResetEventSlim creating = new();
        using ManualResetEventSlim fail = new();
        Task<string> first = Workers.StartThread(() => cache.GetOrAdd("key", FailLater, TestToken));
        Assert.True(creating.Wait(_timeout, TestToken));
        Task<string> second = Workers.StartThread(() => cache.GetOrAdd("key", _ => "second", TestToken));

        await Task.Delay(100, TestToken);
        Assert.False(second.IsCompleted);
        fail.Set();

        await Assert.ThrowsAsync<FormatException>(() => first.WaitAsync(_timeout, TestToken));
        Assert.Equal("second", await second.WaitAsync(_timeout, TestToken));

        string FailLater(string key)
        {
            creating.Set();
            fail.Wait(TestToken);

            throw new FormatException();
        }
    }

    [Fact]
    public async Task GetOrAdd_TokenCancelledWhileAnotherThreadCreates_LeavesAtOnce()
    {
        ExpressionCache<string, string> cache = new(capacity: 2);
        using ManualResetEventSlim creating = new();
        using ManualResetEventSlim finish = new();
        using CancellationTokenSource cancellationTokenSource = new();
        Task<string> creator = Workers.StartThread(() => cache.GetOrAdd("key", CreateLater, TestToken));
        Assert.True(creating.Wait(_timeout, TestToken));
        Task<string> waiter = Workers.StartThread(() => cache.GetOrAdd(
            "key",
            _ => "waiter",
            cancellationTokenSource.Token));

        await Task.Delay(100, TestToken);
        Assert.False(waiter.IsCompleted);
        await cancellationTokenSource.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => waiter.WaitAsync(_timeout, TestToken));
        Assert.False(creator.IsCompleted);
        finish.Set();
        Assert.Equal("creator", await creator.WaitAsync(_timeout, TestToken));
        Assert.Equal("creator", cache.GetOrAdd("key", _ => "later", TestToken));

        string CreateLater(string key)
        {
            creating.Set();
            finish.Wait(TestToken);

            return "creator";
        }
    }

    [Fact]
    public async Task GetOrAdd_KeyDroppedWhileItsValueIsCreated_StillGivesTheValueToWaitingThreads()
    {
        ExpressionCache<string, string> cache = new(capacity: 1);
        using ManualResetEventSlim creating = new();
        using ManualResetEventSlim finish = new();
        Thread? waiterThread = null;
        Task<string> creator = Workers.StartThread(() => cache.GetOrAdd("key", CreateLater, TestToken));
        Assert.True(creating.Wait(_timeout, TestToken));
        Task<string> waiter = Workers.StartThread(WaitForValue);
        Assert.True(SpinWait.SpinUntil(
            () => Volatile.Read(ref waiterThread)?.ThreadState.HasFlag(ThreadState.WaitSleepJoin) == true,
            _timeout));

        cache.GetOrAdd("other", _ => "other", TestToken);
        Assert.False(waiter.IsCompleted);
        finish.Set();

        Assert.Equal("creator", await creator.WaitAsync(_timeout, TestToken));
        Assert.Equal("creator", await waiter.WaitAsync(_timeout, TestToken));
        Assert.Equal("new", cache.GetOrAdd("key", _ => "new", TestToken));

        string WaitForValue()
        {
            Volatile.Write(ref waiterThread, Thread.CurrentThread);

            return cache.GetOrAdd("key", _ => "waiter", TestToken);
        }

        string CreateLater(string key)
        {
            creating.Set();
            finish.Wait(TestToken);

            return "creator";
        }
    }

    [Fact]
    public void Evaluate_RunningExpressionEvaluatesAnotherWithTheSameLanguage_GivesTheResult()
    {
        CSharpExpressionLanguage language = new();
        Func<double?> evaluateInner = () => Evaluate(language, "1 + 2", new ExpressionContext());
        AppContext.SetData("ExpressionCacheTests.Inner", evaluateInner);

        Assert.Equal(
            13,
            Evaluate(
                language,
                "((Func<double?>)AppContext.GetData(\"ExpressionCacheTests.Inner\"))() + 10",
                new ExpressionContext()));
    }

    [Fact]
    public void Evaluate_ManyDocumentShapes_CompilesOnce()
    {
        CSharpExpressionLanguage language = new();
        JsonNode?[] notes = [null, "text", 1.5, true, new JsonArray(), new JsonArray(1, "two"), new JsonObject()];

        for (int number = 0; number < 1000; number++)
        {
            JsonObject order = new()
            {
                ["id"] = number,
                [$"property{number}"] = number,
            };

            if (number % 8 < notes.Length)
            {
                order["note"] = notes[number % 8]?.DeepClone();
            }

            ExpressionContext expressionContext = new ExpressionContext()
                .WithNode("order", order)
                .WithNode($"unused{number}", number);

            Assert.Equal(
                number + 1,
                Evaluate(language, "order.note == null ? order.id + 1 : 1 + order.id", expressionContext));
        }

        Assert.Equal(1, language.CompileCount);
    }

    [Fact]
    public void Evaluate_VariablesInAnotherOrder_CompilesOnceAndGivesEachValueItsName()
    {
        CSharpExpressionLanguage language = new();
        ExpressionContext expressionContext = new();

        Assert.Equal(
            7,
            Evaluate(
                language,
                "left - right",
                expressionContext
                    .WithNode("left", 10)
                    .WithNode("right", 3)));
        Assert.Equal(
            5,
            Evaluate(
                language,
                "left - right",
                expressionContext
                    .WithNode("right", 1)
                    .WithNode("left", 6)));
        Assert.Equal(1, language.CompileCount);
    }

    [Fact]
    public void Evaluate_UsedNameOnlyInSomeContexts_GivesTheResultOfEach()
    {
        CSharpExpressionLanguage language = new();
        ExpressionContext expressionContext = new ExpressionContext()
            .WithNode("Math", new JsonObject { ["PI"] = 3 });

        for (int round = 0; round < 2; round++)
        {
            Assert.Equal(4, Evaluate(language, "Math.PI + 1", expressionContext));
            Assert.Equal(Math.PI + 1, Evaluate(language, "Math.PI + 1", new ExpressionContext()));
        }

        Assert.Equal(2, language.CompileCount);
    }

    [Theory]
    [InlineData("order.")]
    [InlineData("order.items.Nope()")]
    public void Evaluate_DoesNotCompile_CompilesOnceAndGivesTheSameError(string expression)
    {
        CSharpExpressionLanguage language = new();
        ExpressionContext expressionContext = TestShop.CreateContext();

        string first = GetError();

        Assert.Equal(first, GetError());
        Assert.Equal(1, language.CompileCount);

        string GetError()
        {
            return Assert.Throws<InvalidOperationException>(
            () => Evaluate(language, expression, expressionContext)).Message;
        }
    }

    // The token is cancelled when the compiler starts. If the compiler did not stop, the cache would have its result.
    [Fact]
    public async Task Evaluate_CancelledWhileItCompiles_StopsTheCompiler()
    {
        CSharpExpressionLanguage language = new();
        string slowExpression = "new[] { 1 }.Select(a => a).Select(b => b).Sum(c => c"
            + string.Concat(Enumerable.Repeat(" + new[] { 1, 2 }.Select(d => d + 1).Sum()", 200))
            + ")";
        using CancellationTokenSource cancellationTokenSource = new();
        Task<bool> cancellation = Workers.StartThread(() =>
        {
            bool isCompiling = SpinWait.SpinUntil(() => language.CompileCount == 1, TimeSpan.FromMinutes(1));
            cancellationTokenSource.Cancel();

            return isCompiling;
        });

        Assert.Throws<OperationCanceledException>(
            () => ((IExpressionLanguage)language).Evaluate(
                slowExpression,
                new ExpressionContext(),
                cancellationTokenSource.Token));
        Assert.True(await cancellation);

        Evaluate(language, slowExpression, new ExpressionContext());

        Assert.Equal(2, language.CompileCount);
    }

    // The runtime's own compiler also uses more stack for longer code, and would overflow the caller's.
    [Fact]
    public void Run_FirstTime_CompilesNothingOnTheCallersThread()
    {
        RunNewExpression(1);

        Assert.Equal(0, RunNewExpression(2));

        static long RunNewExpression(int number)
        {
            CompiledExpression compiledExpression = ExpressionCompiler.Compile(
                ExpressionParser.ParseMethodBody($"new[] {{ {number} }}.Sum(n => n + {number})"),
                [],
                CompiledCode.Default,
                TestToken);
            long count = JitInfo.GetCompiledMethodCount(currentThread: true);
            compiledExpression.Run([], []);

            return JitInfo.GetCompiledMethodCount(currentThread: true) - count;
        }
    }

    // C# makes a delegate type for such a lambda, whose methods have no code to prepare.
    [Fact]
    public void Evaluate_LambdaWithADefaultValue_Works()
    {
        const string expression = "((Func<int>)(() => { var add = (int x, int y = 2) => x + y; return add(1); }))()";

        Assert.Equal(3, Evaluate(new CSharpExpressionLanguage(), expression, new ExpressionContext()));
    }

    private static double? Evaluate(
        IExpressionLanguage language,
        string expression,
        ExpressionContext expressionContext)
    {
        return language.Evaluate(expression, expressionContext, TestToken)?.GetValue<double>();
    }
}
