using System.Reflection;
using System.Runtime.Loader;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// The package in an <see cref="AssemblyLoadContext"/> of the app, as in a plugin.
/// </summary>
public sealed class LoadContextTests
{
    [Fact]
    public void Evaluate_PackageInItsOwnLoadContext_Works()
    {
        PluginLoadContext context = new();
        Assembly plugin = context.LoadFromAssemblyName(typeof(LoadContextTests).Assembly.GetName());
        MethodInfo evaluate = plugin
            .GetType(typeof(LoadContextTests).FullName!)!
            .GetMethod(nameof(EvaluateFunction), BindingFlags.NonPublic | BindingFlags.Static)!;

        Assert.NotSame(typeof(LoadContextTests).Assembly, plugin);
        Assert.Equal("42", evaluate.CreateDelegate<Func<string>>()());
    }

    private static string EvaluateFunction()
    {
        return TestEvaluator.Evaluate("twice(21)", new TestCode().WithFunctions("twice", "(int number) => number * 2"));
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
