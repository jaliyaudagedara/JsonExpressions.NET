using System.Diagnostics;
using System.Text.Json.Nodes;
using Jint;
using Jint.Native;
using Jint.Runtime;
using Jint.Runtime.Interop;

namespace JsonExpressions.NET.JavaScript.Tests;

public sealed class SafetyTests
{
    // 1,000 strings of 1,000 characters: about 2 MB, well under the 32 MiB default.
    private const string AllocateAboutTwoMegabytes =
        "${{ var a=[]; for(var i=0;i<1000;i++) a.push('x'.repeat(1000)); a.length }}";

    // The text would take 1 GB; this leaves room for the engine and the text written before the limit is reached.
    private const long AllocationBound = 64L * 1024 * 1024;

    private static readonly TimeSpan _generousBound = TimeSpan.FromSeconds(10);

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
    public void Evaluate_UnboundedRecursion_ThrowsRangeError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ (function f(){ return f(); })() }}");

        Assert.Equal("RangeError", TestEvaluator.JavaScriptErrorName(exception));
    }

    [Fact]
    public void Evaluate_UnboundedAllocation_Throws()
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MemoryLimitBytes = 4L * 1024 * 1024,
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ var a=[]; for(;;) a.push('x'.repeat(1000)) }}",
            options);

        Assert.IsType<MemoryLimitExceededException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_RecursionWithinConfiguredDepth_Succeeds()
    {
        JsonNode? result = TestEvaluator.EvaluateString(RecursionTo(2), WithMaxRecursionDepth(3));

        Assert.Equal("1", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_RecursionBeyondConfiguredDepth_ThrowsRangeError()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            RecursionTo(5),
            WithMaxRecursionDepth(3));

        Assert.Equal("RangeError", TestEvaluator.JavaScriptErrorName(exception));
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
            MemoryLimitBytes = 1024 * 1024,
        };

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(AllocateAboutTwoMegabytes, options);

        Assert.IsType<MemoryLimitExceededException>(exception.InnerException);
    }

    [Theory]
    [InlineData("${{ System }}")]
    [InlineData("${{ System.IO.File }}")]
    [InlineData("${{ importNamespace('System') }}")]
    [InlineData("${{ Function('return System')() }}")]
    public void Evaluate_ClrAccess_ThrowsReferenceError(string template)
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(template);

        Assert.Equal("ReferenceError", TestEvaluator.JavaScriptErrorName(exception));
    }

    [Fact]
    public void Evaluate_ClrMembersOnData_AreUndefined()
    {
        JsonNode? result = TestEvaluator.EvaluateString(
            "${{ [typeof System, typeof importNamespace, typeof data.GetType, typeof data.Parent] }}",
            context: TestEvaluator.WithData("{}"));

        Assert.Equal("""["undefined","undefined","undefined","undefined"]""", result?.ToJsonString());
    }

    [Fact]
    public void Evaluate_DynamicImport_Throws()
    {
        TestEvaluator.EvaluateExpectingFailure("${{ import('x') }}");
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
        Exception? exception = null;
        Thread thread = new(
            () => exception = Record.Exception(() => TestEvaluator.EvaluateString("${{ " + expression + " }}")),
            stackSize);

        thread.Start();
        thread.Join();

        Assert.IsType<JsonExpressionException>(exception);
    }

    [Fact]
    public void Evaluate_DeeplyNestedArrayLiteral_ThrowsAndProcessSurvives()
    {
        const int depth = 200_000;

        TestEvaluator.EvaluateExpectingFailure(
            "${{ " + new string('[', depth) + new string(']', depth) + " }}");
    }

    [Fact]
    public void Evaluate_AtomicsWait_ThrowsAtOnce()
    {
        Stopwatch stopwatch = Stopwatch.StartNew();

        TestEvaluator.EvaluateExpectingFailure("${{ Atomics.wait(new Int32Array(new SharedArrayBuffer(4)),0,0) }}");

        Assert.True(stopwatch.Elapsed < _generousBound, $"Took {stopwatch.Elapsed}.");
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

        // Exactly TimeoutException: a RegexMatchTimeoutException would carry the whole input string.
        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.True(stopwatch.Elapsed < _generousBound, $"Took {stopwatch.Elapsed}.");
    }

    [Fact]
    public void Evaluate_ConfigureEngineSetsRegexTimeout_MessageNamesThatTimeout()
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

        TimeoutException timeout = Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.Contains(regexTimeout.ToString(), timeout.Message, StringComparison.Ordinal);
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
    public void Evaluate_WorkAfterScript_IsBoundedByExpressionTimeout(string expression)
    {
        // Converting an object 9,999 times allocates gigabytes, which would reach the memory limit first.
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(500),
            MaxStatements = TestEvaluator.ManyStatements,
            MemoryLimitBytes = TestEvaluator.MuchMemory,
        };
        Stopwatch stopwatch = Stopwatch.StartNew();

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            options);

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.True(stopwatch.Elapsed < _generousBound, $"Took {stopwatch.Elapsed}.");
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

    [Fact]
    public void Evaluate_ResultLongerThanLimit_Throws()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure("${{ 'x'.repeat(5_000_000) }}");

        Assert.IsType<InvalidOperationException>(exception.InnerException);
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
            MemoryLimitBytes = TestEvaluator.MuchMemory,
        };
        long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();

        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure("${{ " + expression + " }}", options);

        long allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;
        Assert.IsType<InvalidOperationException>(exception.InnerException);
        Assert.True(allocated < AllocationBound, $"Allocated {allocated} bytes.");
    }

    // The limit is counted while the text is built, so this checks that the count never runs ahead of the text.
    [Theory]
    [InlineData("({ a: 1, b: 'x', c: undefined, d: () => 1, e: Symbol('s'), f: null })")]
    [InlineData("[undefined, () => 1, Symbol('s'), 1, 'a', 1e21, -0, 0.1, NaN, true, false, null]")]
    [InlineData("({ toJSON() { return { x: 'y' }; } })")]
    [InlineData("({ get g() { return 'got'; } })")]
    [InlineData("[new Date(Date.UTC(2026,0,2)), new String('s'), new Number(3.5), new Boolean(false), Object(Symbol())]")]
    [InlineData("(() => { var s = new String(''); s.toString = () => 'zz'; return [s, s]; })()")]
    [InlineData("[JSON.rawJSON('123'), JSON.rawJSON('\"raw\"'), JSON.rawJSON('null')]")]
    [InlineData("Object.freeze(Object.assign(Object.create(null), { rawJSON: 'not raw' }))")]
    [InlineData("[new Proxy([1, 'two'], {}), new Proxy({ k: 'v' }, {}), new Uint8Array([1, 2]), new Map([[1, 2]])]")]
    [InlineData("({ 'a long name \"\\\\\\n\\u0001\\u00e9': 'v\\t\\u001f\\ud83d\\ude00' })")]
    [InlineData("[[], {}, [[]], { a: {} }, [1, , 3]]")]
    [InlineData("(function () { return arguments; })(1, 'two')")]
    [InlineData("Object.assign(new Error('m'), { a: 1, b: undefined, c: 'x' })")]
    [InlineData("Object.assign(/x/, { a: 'b' })")]
    [InlineData("new Proxy(new Proxy([undefined, 1], {}), {})")]
    [InlineData("new Proxy([1, , 3], {})")]
    [InlineData("(Array.prototype.a = 'b', [Array.prototype, new Proxy(Array.prototype, {})])")]
    public void Evaluate_ResultExactlyAtConfiguredLength_Succeeds(string expression)
    {
        int length = TestEvaluator.EvaluateString("${{ JSON.stringify(" + expression + ").length }}")
            ?.GetValue<int>() ?? 0;

        JsonNode? result = TestEvaluator.EvaluateString("${{ " + expression + " }}", WithMaxResultLength(length));

        Assert.NotNull(result);
    }

    [Fact]
    public void Evaluate_ResultOverConfiguredLength_Throws()
    {
        // 'abcd' is six characters of JSON with its quotes.
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ 'abcd' }}",
            WithMaxResultLength(5));

        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    // Each result is 102 characters of JSON, within MaxResultLength; the third takes the document past 250.
    [Fact]
    public void EvaluateNode_ResultsTogetherOverMaxOutputLength_Throws()
    {
        JsonExpressionEvaluator evaluator = new(
            new JavaScriptExpressionLanguage(WithMaxResultLength(102)),
            new JsonExpressionEvaluatorOptions
            {
                MaxOutputLength = 250,
            });
        JsonArray document = ["${{ 'x'.repeat(100) }}", "${{ 'x'.repeat(100) }}", "${{ 'x'.repeat(100) }}"];

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateNode(document, new ExpressionContext(), TestContext.Current.CancellationToken));

        Assert.Equal("$[2]", exception.Path);
        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void Evaluate_ResultNestedDeeperThanJsonNodeDepth_Throws()
    {
        TestEvaluator.EvaluateExpectingFailure(ResultNestedTo(65));
    }

    [Fact]
    public void Evaluate_ResultNestedAtJsonNodeDepth_Succeeds()
    {
        JsonNode? result = TestEvaluator.EvaluateString(ResultNestedTo(64));

        Assert.IsType<JsonArray>(result);
    }

    [Fact]
    public void Evaluate_DataNestedDeeperThanJintParseDepth_ThrowsNamingTheEntry()
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ typeof data }}",
            context: WithNestedData(65));

        ArgumentException bindingFailure = Assert.IsType<ArgumentException>(exception.InnerException);
        Assert.Contains("'data'", bindingFailure.Message, StringComparison.Ordinal);
        Assert.Null(bindingFailure.InnerException);
    }

    [Fact]
    public void Evaluate_DataNestedAtJintParseDepth_Succeeds()
    {
        JsonNode? result = TestEvaluator.EvaluateString("${{ typeof data }}", context: WithNestedData(64));

        Assert.Equal("object", result?.GetValue<string>());
    }

    // A source that does its work at once does it while the function is created, before the expression runs.
    [Theory]
    [InlineData("(() => { while(true){} })()", "1")]
    [InlineData("() => { while(true){} }", "work()")]
    [InlineData("(() => { var e = new Error(); Object.defineProperty(e, 'name', { get() { for(;;){} } }); throw e; })()", "1")]
    [InlineData("() => /(a+)+$/.test('a'.repeat(40)+'!')", "work()")]
    [InlineData("/(a+)+$/.test('a'.repeat(40)+'!')", "1")]
    public void Evaluate_FunctionRunsPastExpressionTimeout_ThrowsTimeout(string source, string expression)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromMilliseconds(200),
            MaxStatements = TestEvaluator.ManyStatements,
        };

        AssertFunctionFailsWith<TimeoutException>(source, expression, options);
    }

    [Theory]
    [InlineData("(() => { while(true){} })()", "1")]
    [InlineData("() => { while(true){} }", "work()")]
    public void Evaluate_FunctionRunsTooManyStatements_Throws(string source, string expression)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            ExpressionTimeout = TimeSpan.FromSeconds(30),
            MaxStatements = 1_000,
        };

        AssertFunctionFailsWith<StatementsCountOverflowException>(source, expression, options);
    }

    // Creating one of these takes over 100 statements, so three together are well past the limit.
    [Fact]
    public void Evaluate_SeveralFunctionsEachWithinStatementLimit_Succeeds()
    {
        const string source = "(() => { for (let i = 0; i < 100; i++) { i; } return () => 1; })()";
        JavaScriptExpressionLanguageOptions options = new()
        {
            MaxStatements = 250,
        };
        ExpressionContext context = new ExpressionContext()
            .WithFunction("first", source)
            .WithFunction("second", source)
            .WithFunction("third", source);

        JsonNode? result = TestEvaluator.EvaluateString("${{ first() + second() + third() }}", options, context);

        Assert.Equal("3", result?.ToJsonString());
    }

    // Creating one of these allocates over 2 MB, so three together are well past the limit.
    [Fact]
    public void Evaluate_SeveralFunctionsEachWithinMemoryLimit_Succeeds()
    {
        const string source =
            "(() => { var a = []; for (let i = 0; i < 1000; i++) a.push('x'.repeat(1000)); return () => 1; })()";
        JavaScriptExpressionLanguageOptions options = new()
        {
            MemoryLimitBytes = 4L * 1024 * 1024,
        };
        ExpressionContext context = new ExpressionContext()
            .WithFunction("first", source)
            .WithFunction("second", source)
            .WithFunction("third", source);

        JsonNode? result = TestEvaluator.EvaluateString("${{ first() + second() + third() }}", options, context);

        Assert.Equal("3", result?.ToJsonString());
    }

    [Theory]
    [InlineData("(() => { var a=[]; for(;;) a.push('x'.repeat(1000)); })()", "1")]
    [InlineData("() => { var a=[]; for(;;) a.push('x'.repeat(1000)); }", "work()")]
    public void Evaluate_FunctionAllocatesTooMuch_Throws(string source, string expression)
    {
        JavaScriptExpressionLanguageOptions options = new()
        {
            MemoryLimitBytes = 4L * 1024 * 1024,
        };

        AssertFunctionFailsWith<MemoryLimitExceededException>(source, expression, options);
    }

    [Theory]
    [InlineData("(function f() { return f(); })()", "1")]
    [InlineData("() => work()", "work()")]
    public void Evaluate_FunctionRecursesTooDeeply_ThrowsRangeError(string source, string expression)
    {
        JsonExpressionException exception = AssertFunctionFailsWith<JavaScriptErrorException>(source, expression);

        Assert.Equal("RangeError", TestEvaluator.JavaScriptErrorName(exception));
    }

    [Theory]
    [InlineData("(() => { while(true){} })()", "1")]
    [InlineData("() => { while(true){} }", "work()")]
    public void Evaluate_CallerCancelsDuringFunction_ThrowsOperationCanceled(string source, string expression)
    {
        AssertCallerCancellationEndsLoop(
            expression,
            WithLongExpressionTimeout(),
            new ExpressionContext().WithFunction("work", source));
    }

    [Fact]
    public void Evaluate_EvaluatorTimeoutDuringScript_ThrowsDocumentTimeout()
    {
        AssertDocumentTimeoutEndsLoop(WithLongExpressionTimeout());
    }

    [Fact]
    public void Evaluate_ConfigureEngineRemovesConstraints_DocumentTimeoutStillApplies()
    {
        AssertDocumentTimeoutEndsLoop(WithLongExpressionTimeout(RemoveConstraints));
    }

    // The second throws at once, and loops in the getter that gives the error's name.
    [Theory]
    [InlineData("while(true){}")]
    [InlineData("var e = new Error(); Object.defineProperty(e, 'name', { get() { for(;;){} } }); throw e")]
    public void Evaluate_CallerCancelsDuringScript_ThrowsOperationCanceled(string expression)
    {
        AssertCallerCancellationEndsLoop(expression, WithLongExpressionTimeout());
    }

    [Fact]
    public void Evaluate_ConfigureEngineRemovesConstraints_CallerCancellationStillApplies()
    {
        AssertCallerCancellationEndsLoop("while(true){}", WithLongExpressionTimeout(RemoveConstraints));
    }

    private static JsonExpressionException AssertFunctionFailsWith<TInnerException>(
        string source,
        string expression,
        JavaScriptExpressionLanguageOptions? options = null)
        where TInnerException : Exception
    {
        JsonExpressionException exception = TestEvaluator.EvaluateExpectingFailure(
            "${{ " + expression + " }}",
            options,
            new ExpressionContext().WithFunction("work", source));

        Assert.IsType<TInnerException>(exception.InnerException);

        return exception;
    }

    private static void AssertDocumentTimeoutEndsLoop(JavaScriptExpressionLanguageOptions options)
    {
        JsonExpressionEvaluator evaluator = new(
            new JavaScriptExpressionLanguage(options),
            new JsonExpressionEvaluatorOptions
            {
                DocumentTimeout = TimeSpan.FromMilliseconds(200),
            });
        Stopwatch stopwatch = Stopwatch.StartNew();

        JsonExpressionException exception = Assert.Throws<JsonExpressionException>(
            () => evaluator.EvaluateString(
                "${{ while(true){} }}",
                new ExpressionContext(),
                TestContext.Current.CancellationToken));

        Assert.IsType<TimeoutException>(exception.InnerException);
        Assert.True(stopwatch.Elapsed < _generousBound, $"Took {stopwatch.Elapsed}.");
    }

    private static void AssertCallerCancellationEndsLoop(
        string expression,
        JavaScriptExpressionLanguageOptions options,
        ExpressionContext? context = null)
    {
        JsonExpressionEvaluator evaluator = new(new JavaScriptExpressionLanguage(options));
        using CancellationTokenSource caller = new();
        caller.CancelAfter(TimeSpan.FromMilliseconds(200));
        Stopwatch stopwatch = Stopwatch.StartNew();

        Assert.ThrowsAny<OperationCanceledException>(
            () => evaluator.EvaluateString(
                "${{ " + expression + " }}",
                context ?? new ExpressionContext(),
                caller.Token));

        Assert.True(stopwatch.Elapsed < _generousBound, $"Took {stopwatch.Elapsed}.");
    }

    // Longer than _generousBound, so only the document timeout or the caller can end a busy loop in time.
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

    private static ExpressionContext WithNestedData(int depth)
    {
        JsonNode data = JsonValue.Create(1);
        for (int level = 0; level < depth; level++)
        {
            data = new JsonArray(data);
        }

        return new ExpressionContext().WithData("data", data);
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
