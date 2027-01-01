using System.Reflection;
using System.Runtime.Loader;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// The package in an <see cref="AssemblyLoadContext"/> of the app, as in a plugin.
/// </summary>
public sealed class LoadContextTests
{
    [Theory]
    [InlineData("twice(21)", "42")]
    [InlineData("new order { Id = 1 }", "{\"total\":null,\"Id\":1}")]
    [InlineData("new withoutTask()", "{\"Name\":\"n\",\"Pair\":\"1-2\"}")]
    [InlineData("new holder { Value = new List<declared> { new derived() } }", "{\"Value\":[{\"Name\":\"n\"}]}")]
    [InlineData("new holder { Value = new[] { new { x = 1 } }.ToList() }", "{\"Value\":[{\"x\":1}]}")]
    public void Evaluate_PackageInItsOwnLoadContext_Works(string expression, string expected)
    {
        PluginLoadContext pluginLoadContext = new();
        Assembly plugin = pluginLoadContext.LoadFromAssemblyName(typeof(LoadContextTests).Assembly.GetName());
        MethodInfo evaluate = plugin
            .GetType(typeof(LoadContextTests).FullName!)!
            .GetMethod(nameof(EvaluateWithAppCode), BindingFlags.NonPublic | BindingFlags.Static)!;

        Assert.NotSame(typeof(LoadContextTests).Assembly, plugin);
        Assert.Equal(expected, evaluate.CreateDelegate<Func<string, string>>()(expression));
    }

    private static string EvaluateWithAppCode(string expression)
    {
        TestCode testCode = new TestCode()
            .WithFunctions("twice", "(int number) => number * 2")
            .WithLibraries("order", typeof(ResultSerializerTests.Order))
            .WithLibraries("withoutTask", typeof(ResultSerializerTests.WithoutTask))
            .WithLibraries("holder", typeof(ResultSerializerTests.Holder))
            .WithLibraries("declared", typeof(ResultSerializerTests.Declared))
            .WithLibraries("derived", typeof(ResultSerializerTests.Derived));

        return TestEvaluator.Evaluate(expression, testCode);
    }

    private sealed class PluginLoadContext() : AssemblyLoadContext(name: null, isCollectible: true)
    {
        // The other assemblies, such as xUnit, are those of the test run.
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            return assemblyName.Name!.StartsWith("JsonExpressions.NET", StringComparison.Ordinal)
                ? LoadFromAssemblyPath(Path.Combine(AppContext.BaseDirectory, $"{assemblyName.Name}.dll"))
                : null;
        }
    }
}
