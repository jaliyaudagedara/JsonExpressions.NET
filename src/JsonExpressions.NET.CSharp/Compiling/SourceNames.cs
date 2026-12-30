namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// The names in C# text and of the assemblies made from it: those that generated code has, and those that an author can
/// use.
/// </summary>
internal static class SourceNames
{
    public const string PackageName = $"{nameof(JsonExpressions)}.{nameof(NET)}.{nameof(CSharp)}";

    public const string ExpressionAssemblyName = $"{PackageName}.Expression";

    /// <summary>
    /// The start of the name of an assembly with functions. A number comes after it.
    /// </summary>
    public const string FunctionsAssemblyName = $"{PackageName}.Functions";

    /// <summary>
    /// The start of each generated name. Other names are ASCII, and text that uses it is refused, so a generated name
    /// is never the same as another one.
    /// </summary>
    public const string GeneratedPrefix = "ξ";

    public const string GeneratedNamespace = GeneratedPrefix;

    public const string InnerNamespace = $"{GeneratedPrefix}Code";

    /// <summary>
    /// The namespace of the classes with expressions and functions. The names of libraries are inside it, so they come
    /// before those of the usings.
    /// </summary>
    public const string CodeNamespace = $"{GeneratedNamespace}.{InnerNamespace}";

    /// <summary>
    /// The type of all data. Written in full, because a variable or a library can be named <c>JsonExpressionValue</c>
    /// or <c>System</c>.
    /// </summary>
    public const string JsonExpressionValueType = $"global::{PackageName}.{nameof(JsonExpressionValue)}";

    /// <summary>
    /// The class that an expression becomes. Its fields are the context's variables.
    /// </summary>
    public const string ExpressionClass = $"{GeneratedPrefix}Expression";

    /// <summary>
    /// The method of <see cref="ExpressionClass"/> that has the text of the expression as its body.
    /// </summary>
    public const string ExpressionMethod = $"{GeneratedPrefix}Evaluate";

    /// <summary>
    /// The start of the name of a class with functions. A number comes after it.
    /// </summary>
    public const string FunctionClassPrefix = $"{GeneratedPrefix}Functions";

    /// <summary>
    /// The delegates of a language, which each run gives to its object.
    /// </summary>
    public const string Delegates = $"{GeneratedPrefix}delegates";

    /// <summary>
    /// The extern alias of all assemblies of the app. Generated code can name with it what text cannot, such as the
    /// class of a library.
    /// </summary>
    public const string AssembliesAlias = $"{GeneratedPrefix}Assemblies";
}
