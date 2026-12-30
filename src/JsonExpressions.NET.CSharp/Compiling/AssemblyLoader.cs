using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// Loads the assemblies made from C# text. Each is unloaded when nothing refers to it any more.
/// </summary>
internal static class AssemblyLoader
{
    /// <summary>
    /// Loads an assembly that uses the assemblies of the functions. Call it on <see cref="CompileThread"/>.
    /// </summary>
    public static Assembly Load(byte[] image, IReadOnlyList<Assembly> functions)
    {
        Assembly assembly = new ExpressionLoadContext(functions).LoadFromStream(new MemoryStream(image));
        PrepareMethods(assembly);

        return assembly;
    }

    // Otherwise the runtime makes the machine code on the caller's thread, which can have too little stack for long text.
    private static void PrepareMethods(Assembly assembly)
    {
        IEnumerable<MethodBase> methods = assembly.GetTypes()
            .SelectMany(type => type.GetMembers(
                BindingFlags.DeclaredOnly
                | BindingFlags.Public
                | BindingFlags.NonPublic
                | BindingFlags.Static
                | BindingFlags.Instance))
            .OfType<MethodBase>()
            .Where(HasCodeToPrepare);

        foreach (MethodBase method in methods)
        {
            RuntimeHelpers.PrepareMethod(method.MethodHandle);
        }
    }

    // The runtime writes the methods of a delegate itself.
    private static bool HasCodeToPrepare(MethodBase method)
    {
        return !method.IsAbstract
            && !method.ContainsGenericParameters
            && !method.GetMethodImplementationFlags().HasFlag(MethodImplAttributes.Runtime);
    }

    // It must never hold its own assembly, which would then stay loaded for ever.
    private sealed class ExpressionLoadContext(IReadOnlyList<Assembly> functions)
        : AssemblyLoadContext(name: null, isCollectible: true)
    {
        // For all other assemblies, null means the ones of the app.
        protected override Assembly? Load(AssemblyName assemblyName)
        {
            return functions.FirstOrDefault(assembly => assembly.FullName == assemblyName.FullName);
        }
    }
}
