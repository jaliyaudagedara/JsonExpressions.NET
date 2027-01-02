using System.Reflection;

namespace JsonExpressions.NET.Tests;

/// <summary>
/// Writes the public constructors and methods of a type of a language package, with the name of the language left out.
/// So the same type of every language package must give the same lines.
/// </summary>
internal static class PublicMembers
{
    /// <summary>
    /// What stands for the name of the language at the start of a type's name, as in <c>JavaScriptLibrary</c>, and in
    /// the name of a method, as in <c>AddJavaScriptExpressions</c>.
    /// </summary>
    public const string Language = "Language:";

    /// <summary>
    /// Writes each public constructor and method that the type declares, in ordinal order.
    /// </summary>
    public static string[] Describe(Type type, string languagePrefix)
    {
        const BindingFlags declared =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        IEnumerable<string> constructors = type.GetConstructors()
            .Select(constructor => $"new({DescribeParameters(constructor, languagePrefix)})");
        IEnumerable<string> methods = type.GetMethods(declared)
            .Select(method => $"{DescribeType(method.ReturnType, languagePrefix)} "
                + $"{method.Name.Replace(languagePrefix, Language, StringComparison.Ordinal)}"
                + $"({DescribeParameters(method, languagePrefix)})");

        return
        [
            .. constructors
                .Concat(methods)
                .Order(StringComparer.Ordinal),
        ];
    }

    private static string DescribeParameters(MethodBase method, string languagePrefix)
    {
        return string.Join(
            ", ",
            method.GetParameters()
                .Select(parameter => $"{DescribeType(parameter.ParameterType, languagePrefix)} {parameter.Name}"));
    }

    private static string DescribeType(Type type, string languagePrefix)
    {
        string name = type.Name.StartsWith(languagePrefix, StringComparison.Ordinal)
            ? Language + type.Name[languagePrefix.Length..]
            : type.Name;

        IEnumerable<string> arguments = type.GetGenericArguments()
            .Select(argument => DescribeType(argument, languagePrefix));

        return type.IsGenericType
            ? $"{name.Split('`')[0]}<{string.Join(", ", arguments)}>"
            : name;
    }
}
