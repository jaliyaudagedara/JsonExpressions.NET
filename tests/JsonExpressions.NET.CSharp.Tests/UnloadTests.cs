using System.Globalization;
using System.Runtime.CompilerServices;
using JsonExpressions.NET.CSharp.Expressions;
using JsonExpressions.NET.Tests;
using static JsonExpressions.NET.CSharp.Tests.Unloading;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// Compiled expressions and functions leave memory when nothing uses them any more, so an app can run for months.
/// </summary>
public sealed class UnloadTests
{
    private const int ExpressionCount = 20;

    // The place for a number makes each expression a different one. The library "holder" has a property of type object.
    [Theory]
    [InlineData("order.items.Sum(item => item.price) + {0}")]
    [InlineData("new {{ order.id, number = {0} }}")]
    [InlineData("order.items.GroupBy(item => item.sku).Select(group => new {{ group.Key, number = {0} }})")]
    [InlineData("KeyValuePair.Create(\"a\", new {{ number = {0} }})")]
    [InlineData("new[] {{ new {{ number = {0} }} }}.ToList()")]
    [InlineData("new[] {{ new {{ number = {0} }} }}.ToDictionary(item => item.number)")]
    [InlineData(
        "new Dictionary<object, int> {{ [new {{ number = {0} }}] = 1 }}",
        typeof(InvalidOperationException))]
    [InlineData("new[] {{ new {{ number = {0} }} }}.ToLookup(item => item.number)")]
    [InlineData("new[] {{ new {{ number = {0} }} }}.GroupBy(item => item.number).First()")]
    [InlineData("new holder {{ Value = new {{ number = {0} }} }}")]
    [InlineData("new holder {{ Value = new[] {{ new {{ number = {0} }} }}.ToList() }}")]
    [InlineData("new holder {{ Value = new[] {{ new {{ number = {0} }} }}.ToDictionary(item => item.number) }}")]
    [InlineData("new holder {{ Value = new[] {{ new[] {{ new {{ number = {0} }} }}.ToList() }} }}")]
    [InlineData("new holder {{ Value = new[] {{ new[] {{ new {{ number = {0} }} }}.ToList() }}.ToList() }}")]
    [InlineData(
        "order.items.Select(item => item.price > 5 ? item.price : throw new FormatException(\"{0}\"))",
        typeof(FormatException))]
    [InlineData("order.items.Select(f).Select(read => read() + {0})")]
    public void Evaluate_ManyOtherExpressionsLater_UnloadsTheFirstOnes(string format, Type? expectedFailure = null)
    {
        CSharpExpressionLanguage language = new TestCode()
            .WithLibraries("holder", typeof(ResultSerializerTests.Holder))
            .WithFunctions("f", "(JsonExpressionValue item) => (Func<JsonExpressionValue>)(() => item.price)")
            .BuildLanguage();
        List<WeakReference> contexts = EvaluateDifferent(language, format, expectedFailure);

        FillCache(language);

        Assert.Equal(0, GarbageCollection.CountAlive(contexts));
        GC.KeepAlive(language);
    }

    // Without this, the other tests would also pass if the count were always 0.
    [Fact]
    public void CountAlive_AssemblyInUse_IsCounted()
    {
        CSharpExpressionLanguage language = new();
        CompiledExpression first = Compile(language, "1 + 1");
        List<WeakReference> contexts =
        [
            TrackContext(first),
            CompileAnother(language),
        ];

        FillCache(language);

        Assert.Equal(1, GarbageCollection.CountAlive(contexts));
        GC.KeepAlive(first);

        [MethodImpl(MethodImplOptions.NoInlining)]
        static WeakReference CompileAnother(CSharpExpressionLanguage language)
        {
            return TrackContext(Compile(language, "2 + 2"));
        }
    }

    // A service that owns the language and gives it one of its own methods.
    [Theory]
    [InlineData("lookup()")]
    [InlineData("viaText()")]
    public void Evaluate_DelegateThatReachesItsOwnLanguage_IsReleasedWithIt(string expression)
    {
        List<WeakReference> references = EvaluateInServiceWithItsOwnLanguage(expression);

        Assert.Equal(0, GarbageCollection.CountAlive(references));

        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<WeakReference> EvaluateInServiceWithItsOwnLanguage(string expression)
        {
            LanguageOwner owner = new();
            CSharpExpressionLanguage language = new TestCode()
                .WithFunctions("lookup", owner.Lookup)
                .WithFunctions("viaText", "() => lookup()")
                .BuildLanguage();
            owner.Language = language;

            Assert.Equal("1", Evaluate(language, expression));

            return
            [
                new WeakReference(language),
                new WeakReference(owner),
                TrackContext(language.FunctionsAssembly),
                TrackContext(Compile(language, expression)),
            ];
        }
    }

    [Fact]
    public void Evaluate_FunctionThatGivesAnAnonymousType_IsReleasedWithItsLanguage()
    {
        List<WeakReference> references = EvaluateFunction();

        Assert.Equal(0, GarbageCollection.CountAlive(references));

        [MethodImpl(MethodImplOptions.NoInlining)]
        static List<WeakReference> EvaluateFunction()
        {
            CSharpExpressionLanguage language = new TestCode()
                .WithFunctions("create", "object () => new { number = 1 }")
                .BuildLanguage();

            Assert.Equal("{\"number\":1}", Evaluate(language, "create()"));

            return
            [
                TrackContext(language.FunctionsAssembly),
            ];
        }
    }

    [Fact]
    public async Task Evaluate_DroppedFromTheCacheWhileItRuns_FinishesAndIsThenUnloaded()
    {
        const string expression = "new[] { wait() }.Select(number => new { number }).Sum(item => item.number)";
        using ManualResetEventSlim running = new();
        using ManualResetEventSlim mayContinue = new();
        TestCode testCode = new TestCode()
            .WithFunctions("wait", () =>
            {
                running.Set();
                mayContinue.Wait();

                return 6;
            });
        CSharpExpressionLanguage language = testCode.BuildLanguage();
        List<WeakReference> contexts = [TrackContext(Compile(language, expression))];
        Task<string?> evaluation = Workers.StartThread(() => Evaluate(language, expression));
        Assert.True(running.Wait(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken));

        FillCache(language);
        int loadedWhileRunning = GarbageCollection.CountAlive(contexts);
        mayContinue.Set();

        Assert.Equal("6", await evaluation);
        Assert.Equal(1, loadedWhileRunning);
        Assert.Equal(0, GarbageCollection.CountAlive(contexts));
        GC.KeepAlive(language);
    }

    // Temporary references stay in the methods that are not inlined, so that none is left in the one that counts.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static List<WeakReference> EvaluateDifferent(
        CSharpExpressionLanguage language,
        string format,
        Type? expectedFailure)
    {
        List<WeakReference> contexts = [];
        for (int number = 0; number < ExpressionCount; number++)
        {
            string expression = string.Format(CultureInfo.InvariantCulture, format, number);
            Exception? exception = Record.Exception(() => Evaluate(language, expression));

            Assert.Equal(expectedFailure, exception?.GetType());
            contexts.Add(TrackContext(Compile(language, expression)));
        }

        Assert.Equal(ExpressionCount, language.CompileCount);

        return contexts;
    }

    // Text that is not C# also takes a place in the cache, and costs little.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void FillCache(CSharpExpressionLanguage language)
    {
        for (int number = 0; number < CSharpExpressionLanguage.CacheCapacity; number++)
        {
            Record.Exception(() => Compile(language, $"{number} {number}"));
        }
    }
}
