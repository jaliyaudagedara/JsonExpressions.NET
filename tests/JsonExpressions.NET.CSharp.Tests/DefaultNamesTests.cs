using JsonExpressions.NET.CSharp.Compiling;

namespace JsonExpressions.NET.CSharp.Tests;

// People store expressions, and no build checks those. A name that is new by default can change what they mean, so a
// change of these lists is a breaking change.
public sealed class DefaultNamesTests
{
    [Fact]
    public void DefaultScope_Usings_AreTheKnownOnes()
    {
        string[] expected =
        [
            "using global::@System;",
            "using global::@System.@Collections.@Generic;",
            "using global::@System.@Globalization;",
            "using global::@System.@Linq;",
            "using global::@System.@Text;",
            "using global::@System.@Text.@Json;",
            "using global::@System.@Text.@Json.@Nodes;",
            "using global::@System.@Text.@RegularExpressions;",
            "using global::@JsonExpressions.@NET.@CSharp;",
        ];

        Assert.Equal(expected, CompilationScope.Default.UsingDirectives.Split('\n'));
    }

    [Fact]
    public void DefaultScope_Assemblies_AreTheKnownOnes()
    {
        string[] expected =
        [
            "System.Private.CoreLib",
            "System.Runtime",
            "System.Collections",
            "System.Linq",
            "System.Private.Uri",
            "System.Runtime.Numerics",
            "System.Text.RegularExpressions",
            "System.Text.Json",
            "System.Security.Cryptography",
            "JsonExpressions.NET.CSharp",
        ];

        Assert.Equal(expected, CompilationScope.DefaultAssemblies.Select(assembly => assembly.GetName().Name));
    }

    // Every expression has a using for this namespace.
    [Fact]
    public void PackageNamespace_PublicTypes_AreTheKnownOnes()
    {
        string[] expected =
        [
            "CSharpExpressionLanguage",
            "CSharpExpressionLanguageBuilder",
            "CSharpExpressionLanguageOptions",
            "JsonExpressionValue",
            "JsonExpressionValueExtensions",
        ];

        IEnumerable<string> names = typeof(CSharpExpressionLanguage).Assembly.GetExportedTypes()
            .Where(type => type.Namespace == typeof(CSharpExpressionLanguage).Namespace)
            .Select(type => type.Name)
            .Order(StringComparer.Ordinal);

        Assert.Equal(expected, names);
    }
}
