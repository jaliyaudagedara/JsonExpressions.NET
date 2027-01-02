using System.Globalization;
using System.Reflection;
using System.Text;
using Microsoft.CodeAnalysis;

namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// Writes the full names of types as generated code needs them.
/// </summary>
internal static class TypeNames
{
    private const string Global = "global::";

    private const string Alias = $"{SourceNames.AssembliesAlias}::";

    private static readonly SymbolDisplayFormat _format = SymbolDisplayFormat.FullyQualifiedFormat
        .AddMiscellaneousOptions(SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    /// <summary>
    /// Finds the assemblies of a type, of its items and of its type arguments.
    /// </summary>
    public static IEnumerable<Assembly> FindAssemblies(Type type)
    {
        return type.IsArray
            ? FindAssemblies(type.GetElementType()!)
            : type.GetGenericArguments()
                .SelectMany(FindAssemblies)
                .Prepend(type.Assembly);
    }

    /// <summary>
    /// Writes a type that C# found.
    /// </summary>
    public static string Write(ITypeSymbol type)
    {
        return type.ToDisplayString(_format).Replace(Global, Alias, StringComparison.Ordinal);
    }

    /// <summary>
    /// Writes a type of the app. Each part has an @, because a name can be a C# keyword.
    /// </summary>
    public static string Write(Type type)
    {
        StringBuilder ranks = new();

        // C# writes the outer array first: int[][,] is an array of int[,].
        while (type.IsArray)
        {
            ranks.Append('[').Append(',', type.GetArrayRank() - 1).Append(']');
            type = type.GetElementType()!;
        }

        return $"{WriteDefinition(type, new Queue<Type>(type.GetGenericArguments()))}{ranks}";
    }

    // A nested type has the arguments of the types around it first.
    private static string WriteDefinition(Type type, Queue<Type> arguments)
    {
        string container = type.DeclaringType is null
            ? string.Concat((type.Namespace ?? string.Empty)
                .Split('.', StringSplitOptions.RemoveEmptyEntries)
                .Select(part => $"@{part}.")
                .Prepend(Alias))
            : $"{WriteDefinition(type.DeclaringType, arguments)}.";

        // A generic type has the number of its own parameters after its name.
        string[] name = type.Name.Split('`');

        if (name.Length == 1)
        {
            return $"{container}@{name[0]}";
        }

        int count = int.Parse(name[1], CultureInfo.InvariantCulture);
        string[] own = [.. Enumerable.Range(0, count).Select(_ => Write(arguments.Dequeue()))];

        return $"{container}@{name[0]}<{string.Join(", ", own)}>";
    }
}
