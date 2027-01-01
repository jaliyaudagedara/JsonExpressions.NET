using System.Text.RegularExpressions;

namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// Writes the C# around some text, with the extension properties that make each <c>value.name</c> in it compile, and
/// hides it in messages.
/// </summary>
internal static partial class GeneratedSource
{
    private const string PropertyClass = $"{SourceNames.GeneratedPrefix}Property_";

    // How C# starts a message about a method as a whole, such as one that does not return a value on every path.
    private const string ExpressionMethodAtStart =
        $"'{SourceNames.ExpressionClass}.{SourceNames.ExpressionMethod}()': ";

    /// <summary>
    /// Writes a file with a generated class.
    /// </summary>
    public static string CreateFile(CompilationScope compilationScope, string directives, string type)
    {
        return
            $$"""
            namespace {{SourceNames.GeneratedNamespace}}
            {
                extern alias {{SourceNames.AssembliesAlias}};
                {{compilationScope.UsingDirectives}}

                namespace {{SourceNames.InnerNamespace}}
                {
                    {{directives}}

                    {{type}}
                }
            }
            """;
    }

    /// <summary>
    /// Writes a class for each name, which gives <see cref="JsonExpressionValue"/> a property with it. In one class,
    /// the properties <c>total</c> and <c>get_total</c> would clash.
    /// </summary>
    public static string CreateProperties(IEnumerable<string> propertyNames)
    {
        const string parameter = $"{SourceNames.GeneratedPrefix}value";
        const string getProperty = nameof(JsonExpressionValue.GetProperty);
        IEnumerable<string> classes = propertyNames.Select(
            name =>
                $$"""
                internal static class {{PropertyClass}}{{name}}
                {
                    extension({{SourceNames.JsonExpressionValueType}} {{parameter}})
                    {
                        public {{SourceNames.JsonExpressionValueType}} @{{name}} =>
                            {{SourceNames.JsonExpressionValueType}}.{{getProperty}}({{parameter}}, "{{name}}");
                    }
                }

                """);

        return $"namespace {SourceNames.GeneratedNamespace};\n\n{string.Concat(classes)}";
    }

    /// <summary>
    /// Removes the generated names from a compiler message: a generated property is shown as one of
    /// <see cref="JsonExpressionValue"/>, and variables and functions by their names alone.
    /// </summary>
    public static string HideGeneratedNames(string message)
    {
        string withoutNames = GeneratedNamespacePattern()
            .Replace(message, string.Empty)
            .Replace(ExpressionMethodAtStart, string.Empty, StringComparison.Ordinal)
            .Replace($"{SourceNames.ExpressionClass}.", string.Empty, StringComparison.Ordinal);

        return FunctionClassPattern().Replace(
            GeneratedPropertyPattern().Replace(withoutNames, $"{nameof(JsonExpressionValue)}."),
            string.Empty);
    }

    // At the start of a word only, because a name in the text can end with the same letter.
    [GeneratedRegex(
        $@"(?<!\w){SourceNames.GeneratedNamespace}\.({SourceNames.InnerNamespace}\.)?",
        RegexOptions.CultureInvariant)]
    private static partial Regex GeneratedNamespacePattern();

    [GeneratedRegex(
        $@"{PropertyClass}\w+\.extension\({nameof(JsonExpressionValue)}\)\.",
        RegexOptions.CultureInvariant)]
    private static partial Regex GeneratedPropertyPattern();

    [GeneratedRegex($@"{SourceNames.FunctionClassPrefix}[0-9]+\.", RegexOptions.CultureInvariant)]
    private static partial Regex FunctionClassPattern();
}
