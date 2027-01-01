using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Jint;
using Jint.Native;
using Jint.Runtime;
using Jint.Runtime.Interop;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class SafetyTests
{
    // 1,000 strings of 1,000 characters: about 2 MB, well under the 32 MiB default.
    private const string AllocateAboutTwoMegabytes =
        "${{ var a=[]; for(var i=0;i<1000;i++) a.push('x'.repeat(1000)); a.length }}";

    // The text would take 1 GB; this leaves room for the engine and the text written before the limit is reached.
    private const long AllocationBound = 64L * 1024 * 1024;

    [Fact]
    public void Evaluate_InfiniteLoop_ThrowsTimeoutWithPath()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(200),
            MaxStatements = TestEvaluator.ManyStatements,
        };
        string json =
            """
            {
                "items": [
                    {
                        "wait": "${{ while(true){} }}"
                    }
                ]
            }
            """;

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => TestEvaluator.EvaluateJson(json, new ExpressionContext(), options));

        Assert.Equal("$.items[0].wait", exception.Path);
        Assert.IsType<TimeoutException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_TooManyStatements_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromSeconds(30),
            MaxStatements = 1000,
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure("${{ for(;;){} }}", options);

        Assert.IsType<StatementsCountOverflowException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_RecursionWithinConfiguredDepth_Succeeds()
    {
        JsonNode? result = TestEvaluator.EvaluateString(RecursionTo(2), WithMaxRecursionDepth(3));

        Assert.Equal("1", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_RecursionBeyondConfiguredDepth_Throws()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            RecursionTo(5),
            WithMaxRecursionDepth(3));

        Assert.IsType<RecursionDepthOverflowException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_BoundedAllocationUnderDefaultLimit_Succeeds()
    {
        JsonNode? result = TestEvaluator.EvaluateString(AllocateAboutTwoMegabytes);

        Assert.Equal("1000", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_BoundedAllocationOverConfiguredLimit_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxMemoryBytes = 1024 * 1024,
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(AllocateAboutTwoMegabytes, options);

        Assert.IsType<MemoryLimitExceededException>(exception.InnerException);
    }

    [Theory]
    [InlineData("${{ System }}")]
    [InlineData("${{ System.IO.File }}")]
    [InlineData("${{ importNamespace('System') }}")]
    [InlineData("${{ Function('return System')() }}")]
    public void Evaluate_ClrAccess_Throws(string value)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(value);

        JavaScriptException error = Assert.IsType<JavaScriptException>(exception.InnerException);
        Assert.EndsWith(" is not defined", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Evaluate_ClrMembersOnAVariable_AreUndefined()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ [typeof System, typeof importNamespace, typeof data.GetType, typeof data.Parent] }}",
            expressionContext: TestEvaluator.WithJson("data", "{}"));

        Assert.Equal("""["undefined","undefined","undefined","undefined"]""", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_DynamicImport_Throws()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure("${{ import('x') }}");

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Theory]
    [InlineData("var o={toString(){return ''+o}}; ''+o")]
    [InlineData("var p=new Proxy({},{get(t,k,r){return r[k]}}); p.x")]
    [InlineData("var e='eval(e)'; eval(e)")]
    [InlineData("var a=[]; for(var i=0;i<30000;i++) a=[a]; a")]
    [InlineData("var a=[]; for(var i=0;i<30000;i++) a=[a]; a.flat(Infinity)")]
    public void Evaluate_StackOverflow_ThrowsAndProcessSurvives(string expression)
    {
        // The default stack is larger on Linux than on Windows, large enough there for flat(Infinity) to succeed.
        const int stackSize = 1024 * 1024;
        Exception? exception = Workers.RunWithStack(
            stackSize,
            () => TestEvaluator.EvaluateString("${{ " + expression + " }}"));

        Assert.IsType<JsonExpressionException>(exception);
    }

    [Fact]
    public void Evaluate_DeeplyNestedArrayLiteral_ThrowsAndProcessSurvives()
    {
        const int depth = 200_000;

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + new string('[', depth) + new string(']', depth) + " }}");

        Assert.IsType<InsufficientExecutionStackException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_AtomicsWait_ThrowsAtOnce()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ Atomics.wait(new Int32Array(new SharedArrayBuffer(4)),0,0) }}");

        Assert.IsType<JavaScriptException>(exception.InnerException);
        Assert.True(stopwatch.Elapsed < TestEvaluator.GenerousBound, $"Took {stopwatch.Elapsed}.");
    }

    [Fact]
    public void Evaluate_CatastrophicBacktracking_IsBoundedByExpressionTimeout()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(500),
        };
        Stopwatch stopwatch = Stopwatch.StartNew();

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ /(a+)+$/.test('a'.repeat(40)+'!') }}",
            options);

        Assert.IsType<RegexMatchTimeoutException>(exception.InnerException);
        Assert.True(stopwatch.Elapsed < TestEvaluator.GenerousBound, $"Took {stopwatch.Elapsed}.");
    }

    // Jint checks every constraint once in 10,000 steps of a built-in function. These are fewer, and all of them take
    // far longer than GenerousBound.
    [Fact]
    public void Evaluate_LongBuiltInCall_IsBoundedByExpressionTimeout()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(300),
            MaxMemoryBytes = TestEvaluator.MuchMemory,
        };
        Stopwatch stopwatch = Stopwatch.StartNew();

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ var rows = new Array(1000).fill(new Array(1000).fill(1)); "
                + "new Array(5000).fill(rows).forEach(Function.prototype.call.bind(rows.join)) }}",
            options);

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.True(stopwatch.Elapsed < TestEvaluator.GenerousBound, $"Took {stopwatch.Elapsed}.");
    }

    [Fact]
    public void Evaluate_ConfigureEngineSetsRegexTimeout_StopsAtThatTimeout()
    {
        TimeSpan regexTimeout = TimeSpan.FromMilliseconds(100);
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromSeconds(30),
            ConfigureEngine = engineOptions => engineOptions.Constraints.RegexTimeout = regexTimeout,
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ /(a+)+$/.test('a'.repeat(40)+'!') }}",
            options);

        RegexMatchTimeoutException timeout = Assert.IsType<RegexMatchTimeoutException>(exception.InnerException);
        Assert.Equal(regexTimeout, timeout.MatchTimeout);
    }

    [Theory]
    [InlineData("new Promise(() => {})")]
    [InlineData("Promise.resolve().then(() => { for(;;){} })")]
    [InlineData("({ toJSON() { for(;;){} } })")]
    [InlineData("({ get x() { for(;;){} } })")]
    [InlineData("var o={}; for(var i=0;i<9999;i++) o['k'+i]=undefined; new Array(9999).fill(o)")]
    [InlineData("var o={}; for(var i=0;i<9999;i++) o['k'+i]=undefined; var a=[]; for(var j=0;j<9999;j++) a.push(new Proxy(o,{})); a")]
    [InlineData("var o={}; for(var i=0;i<19999;i++) Object.defineProperty(o,'k'+i,{value:0}); new Array(9999).fill(o)")]
    [InlineData("var p = new Proxy({}, { ownKeys: Reflect.ownKeys.bind(null, new Uint8Array(2e4)) }); new Array(9999).fill(p)")]
    public void Evaluate_WorkAfterExpression_IsBoundedByExpressionTimeout(string expression)
    {
        // Converting an object 9,999 times allocates gigabytes, which would reach the memory limit first.
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(500),
            MaxStatements = TestEvaluator.ManyStatements,
            MaxMemoryBytes = TestEvaluator.MuchMemory,
        };
        Stopwatch stopwatch = Stopwatch.StartNew();

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            options);

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.True(stopwatch.Elapsed < TestEvaluator.GenerousBound, $"Took {stopwatch.Elapsed}.");
    }

    // Only the check after each step can see these overruns: wait is a built-in function to Jint, so no limit is
    // checked when it returns. The second waits in the conversion's last step.
    [Theory]
    [InlineData("wait()")]
    [InlineData("new Proxy({}, { ownKeys: wait })")]
    public void Evaluate_ValueGivenAfterExpressionTimeout_ThrowsTimeout(string expression)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(500),
            ConfigureEngine = engineOptions => engineOptions.Configure(
                engine => engine.SetValue("wait", new ClrFunction(engine, "wait", (_, _) =>
                {
                    Thread.Sleep(700);

                    return new JsArray(engine);
                }))),
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            options);

        Assert.IsType<TimeoutException>(exception.InnerException);
    }

    // The conversion calls into the engine for each Proxy, which must not start the memory limit again.
    [Fact]
    public void Evaluate_ConversionOverMemoryLimit_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromSeconds(30),
            MaxResultLength = int.MaxValue,
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ new Array(100).fill(new Proxy(new Array(9999), {})) }}",
            options);

        Assert.IsType<MemoryLimitExceededException>(exception.InnerException);
    }

    // Each repeats one long value or name: hundreds of millions of characters if built in full. The memory limit is
    // raised, so that only the length limit can stop the expression early.
    [Theory]
    [InlineData("var s = 'x'.repeat(1e6); new Array(500).fill(s)")]
    [InlineData("var s = JSON.rawJSON('\"' + 'x'.repeat(1e6) + '\"'); new Array(500).fill(s)")]
    [InlineData("var s = new String(''), t = 'x'.repeat(1e6); s.toString = () => t; new Array(500).fill(s)")]
    [InlineData("var k = 'x'.repeat(1e6); new Array(500).fill(new Proxy({ [k]: 0 }, {}))")]
    [InlineData("var k = 'x'.repeat(1e6), e = new Error(); e[k] = 0; new Array(500).fill(e)")]
    [InlineData("var k = 'x'.repeat(1e6), a = (function () { return arguments; })(); a[k] = 0; new Array(500).fill(a)")]
    [InlineData("var k = 'x'.repeat(1e6); Array.prototype[k] = 0; new Array(500).fill(new Proxy(Array.prototype, {}))")]
    public void Evaluate_RepeatedValueLongerThanLimit_ThrowsBeforeBuildingText(string expression)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxMemoryBytes = TestEvaluator.MuchMemory,
        };
        JsonExpressionException? exception = null;

        long allocated = TestEvaluator.MeasureAllocation(
            () => exception = TestEvaluator.EvaluateExpectingFailure("${{ " + expression + " }}", options));

        Assert.IsType<InvalidOperationException>(exception?.InnerException);
        Assert.True(allocated < AllocationBound, $"Allocated {allocated} bytes.");
    }

    // The limit is counted while the text is built, so this checks that the count never runs ahead of the text.
    [Theory]
    [InlineData("({ a: 1, b: 'x', c: undefined, d: () => 1, e: Symbol('s'), f: null })")]
    [InlineData("[undefined, () => 1, Symbol('s'), 1, 'a', 1e21, -0, 0.1, NaN, true, false, null]")]
    [InlineData("({ toJSON() { return { x: 'y' }; } })")]
    [InlineData("({ get g() { return 'got'; } })")]
    [InlineData("[new Date(Date.UTC(2026,0,2)), new String('s'), new Number(3.5), new Boolean(false), Object(Symbol())]")]
    [InlineData("({ 'a long name \"\\\\\\n\\u0001\\u00e9': 'v\\t\\u001f\\ud83d\\ude00' })")]
    [InlineData("[[], {}, [[]], { a: {} }, [1, , 3]]")]
    public void Evaluate_ResultExactlyAtConfiguredLength_Succeeds(string expression)
    {
        int length = TestEvaluator.EvaluateString("${{ JSON.stringify(" + expression + ").length }}")
            ?.GetValue<int>() ?? 0;

        JsonNode? result = TestEvaluator.EvaluateString("${{ " + expression + " }}", WithMaxResultLength(length));

        Assert.NotNull(result);
    }

    // Each result is one character longer than the limit when it is written as JSON.
    [Theory]
    [InlineData("'abcd'", 5)]
    [InlineData("[12345]", 6)]
    [InlineData("-(10n ** 30n)", 31)]
    public void Evaluate_ResultOverConfiguredLength_Throws(string expression, int maxResultLength)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            WithMaxResultLength(maxResultLength));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_ResultNestedDeeperThanJsonNodeDepth_Throws()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(ResultNestedTo(65));

        Assert.IsAssignableFrom<JsonException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_ResultNestedAtJsonNodeDepth_Succeeds()
    {
        JsonNode? result = TestEvaluator.EvaluateString(ResultNestedTo(64));

        Assert.IsType<JsonArray>(result);
    }

    [Fact]
    public void Evaluate_VariableNestedDeeperThanJintParseDepth_ThrowsNamingTheVariable()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ typeof data }}",
            expressionContext: WithNestedVariable(65));

        ArgumentException bindingFailure = Assert.IsType<ArgumentException>(exception.InnerException);
        Assert.Contains("'data'", bindingFailure.Message, StringComparison.Ordinal);
        Assert.IsAssignableFrom<JsonException>(bindingFailure.InnerException);
    }

    [Fact]
    public void Evaluate_VariableNestedAtJintParseDepth_Succeeds()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ typeof data }}",
            expressionContext: WithNestedVariable(64));

        Assert.Equal("object", result?.GetValue<string>());
    }

    [Theory]
    [InlineData("() => { while(true){} }")]
    [InlineData("() => /(a+)+$/.test('a'.repeat(40)+'!')")]
    public void Evaluate_FunctionRunsPastExpressionTimeout_ThrowsTimeout(string text)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(200),
            MaxStatements = TestEvaluator.ManyStatements,
        };

        AssertFunctionFailsWith<TimeoutException>(text, options);
    }

    [Fact]
    public void Evaluate_FunctionRunsTooManyStatements_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromSeconds(30),
            MaxStatements = 1_000,
        };

        AssertFunctionFailsWith<StatementsCountOverflowException>("() => { while(true){} }", options);
    }

    // Creating one of these takes over 100 statements, so three together are well past the limit.
    [Fact]
    public void Evaluate_SeveralFunctionsEachWithinStatementLimit_Succeeds()
    {
        const string text = "(() => { for (let i = 0; i < 100; i++) { i; } return () => 1; })()";
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxStatements = 250,
        };
        TestCode testCode = new TestCode()
            .WithFunctions("first", text)
            .WithFunctions("second", text)
            .WithFunctions("third", text);

        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ first() + second() + third() }}",
            testCode.BuildLanguage(options));

        Assert.Equal("3", result?.ToJsonString());
    }

    // Creating one of these allocates over 2 MB, so three together are well past the limit.
    [Fact]
    public void Evaluate_SeveralFunctionsEachWithinMemoryLimit_Succeeds()
    {
        const string text =
            "(() => { var a = []; for (let i = 0; i < 1000; i++) a.push('x'.repeat(1000)); return () => 1; })()";
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxMemoryBytes = 4L * 1024 * 1024,
        };
        TestCode testCode = new TestCode()
            .WithFunctions("first", text)
            .WithFunctions("second", text)
            .WithFunctions("third", text);

        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ first() + second() + third() }}",
            testCode.BuildLanguage(options));

        Assert.Equal("3", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_FunctionAllocatesTooMuch_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxMemoryBytes = 4L * 1024 * 1024,
        };

        AssertFunctionFailsWith<MemoryLimitExceededException>(
            "() => { var a=[]; for(;;) a.push('x'.repeat(1000)); }",
            options);
    }

    [Fact]
    public void Evaluate_FunctionRecursesTooDeeply_Throws()
    {
        AssertFunctionFailsWith<RecursionDepthOverflowException>(
            "() => work()",
            new JavaScriptExpressionLanguageOptions());
    }

    [Fact]
    public void Evaluate_CallerCancelsDuringFunction_ThrowsOperationCanceled()
    {
        TestCode testCode = new TestCode()
            .WithFunctions("work", "() => { while(true){} }");

        AssertCallerCancellationEndsLoop("work()", testCode.BuildLanguage(WithLongExpressionTimeout()));
    }

    [Fact]
    public void Evaluate_EvaluationTimeoutDuringExpression_ThrowsEvaluationTimeout()
    {
        AssertEvaluationTimeoutEndsLoop(WithLongExpressionTimeout());
    }

    [Fact]
    public void Evaluate_ConfigureEngineRemovesConstraints_EvaluationTimeoutStillApplies()
    {
        AssertEvaluationTimeoutEndsLoop(WithLongExpressionTimeout(RemoveConstraints));
    }

    [Fact]
    public void Evaluate_CallerCancelsDuringExpression_ThrowsOperationCanceled()
    {
        AssertCallerCancellationEndsLoop(
            "while(true){}",
            new JavaScriptExpressionLanguage(WithLongExpressionTimeout()));
    }

    [Fact]
    public void Evaluate_ConfigureEngineRemovesConstraints_CallerCancellationStillApplies()
    {
        AssertCallerCancellationEndsLoop(
            "while(true){}",
            new JavaScriptExpressionLanguage(WithLongExpressionTimeout(RemoveConstraints)));
    }

    // The expression calls the function. A text that fails while its function is created is refused by the language.
    private static void AssertFunctionFailsWith<TInnerException>(
        string text,
        JavaScriptExpressionLanguageOptions options)
        where TInnerException : Exception
    {
        TestCode testCode = new TestCode()
            .WithFunctions("work", text);

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ work() }}",
            testCode.BuildLanguage(options));

        Assert.IsType<TInnerException>(exception.InnerException, exactMatch: false);
    }

    private static void AssertEvaluationTimeoutEndsLoop(JavaScriptExpressionLanguageOptions options)
    {
        JsonExpressionEvaluator evaluator = new(
            new JavaScriptExpressionLanguage(options),
            new JsonExpressionEvaluatorOptions
            {
                EvaluationTimeout = TimeSpan.FromMilliseconds(200),
            });
        Stopwatch stopwatch = Stopwatch.StartNew();

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateString(
                "${{ while(true){} }}",
                new ExpressionContext(),
                TestContext.Current.CancellationToken));

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.True(stopwatch.Elapsed < TestEvaluator.GenerousBound, $"Took {stopwatch.Elapsed}.");
    }

    private static void AssertCallerCancellationEndsLoop(string expression, JavaScriptExpressionLanguage language)
    {
        JsonExpressionEvaluator evaluator = new(language);
        using CancellationTokenSource caller = new();
        caller.CancelAfter(TimeSpan.FromMilliseconds(200));
        Stopwatch stopwatch = Stopwatch.StartNew();

        Assert.ThrowsAny<OperationCanceledException>(
            () => evaluator.EvaluateString(
                "${{ " + expression + " }}",
                new ExpressionContext(),
                caller.Token));

        Assert.True(stopwatch.Elapsed < TestEvaluator.GenerousBound, $"Took {stopwatch.Elapsed}.");
    }

    // Longer than TestEvaluator.GenerousBound, so only the evaluation timeout or the caller can end a busy loop in time.
    private static JavaScriptExpressionLanguageOptions WithLongExpressionTimeout(
        Action<Options>? configureEngine = null)
    {
        return new JavaScriptExpressionLanguageOptions
        {
            ExpressionTimeout = TimeSpan.FromSeconds(30),
            MaxStatements = TestEvaluator.ManyStatements,
            ConfigureEngine = configureEngine,
        };
    }

    private static void RemoveConstraints(Options engineOptions)
    {
        engineOptions.WithoutConstraint(_ => true);
    }

    private static ExpressionContext WithNestedVariable(int depth)
    {
        JsonNode data = JsonValue.Create(1);
        for (int level = 0; level < depth; level++)
        {
            data = new JsonArray(data);
        }

        return new ExpressionContext()
            .WithNode("data", data);
    }

    private static JavaScriptExpressionLanguageOptions WithMaxRecursionDepth(int depth)
    {
        return new JavaScriptExpressionLanguageOptions
        {
            MaxRecursionDepth = depth,
        };
    }

    private static JavaScriptExpressionLanguageOptions WithMaxResultLength(int length)
    {
        return new JavaScriptExpressionLanguageOptions
        {
            MaxResultLength = length,
        };
    }

    // Calls f this many times deep, then returns 1.
    private static string RecursionTo(int depth)
    {
        return "${{ (function f(n){ return n > 1 ? f(n - 1) : n; })(" + depth + ") }}";
    }

    private static string ResultNestedTo(int depth)
    {
        return "${{ var a=1; for(var i=0;i<" + depth + ";i++) a=[a]; a }}";
    }
}
