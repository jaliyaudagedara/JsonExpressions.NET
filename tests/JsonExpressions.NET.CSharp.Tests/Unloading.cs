using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using JsonExpressions.NET.CSharp.Expressions;
using JsonExpressions.NET.Tests;

namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// What the tests share that check when the compiled code of a language is unloaded. Nothing here is inlined, so that a
/// test keeps nothing alive that it did not name.
/// </summary>
internal static class Unloading
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static CompiledExpression Compile(CSharpExpressionLanguage language, string expression)
    {
        return language.GetCompiled(
            expression,
            TestShop.CreateContext().Variables.ContainsKey,
            TestContext.Current.CancellationToken);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    public static string? Evaluate(IExpressionLanguage language, string expression)
    {
        return language
            .Evaluate(expression, TestShop.CreateContext(), TestContext.Current.CancellationToken)?
            .ToJsonString();
    }

    // An ordinary weak reference is empty as soon as the context is finalized, also when its assembly stays loaded.
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static WeakReference TrackContext(Assembly? assembly)
    {
        return new WeakReference(AssemblyLoadContext.GetLoadContext(assembly!), trackResurrection: true);
    }

    public static WeakReference TrackContext(CompiledExpression expression)
    {
        return TrackContext(expression.Run.Method.Module.Assembly);
    }
}
