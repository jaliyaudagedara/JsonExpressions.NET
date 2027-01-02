using System.Collections.Frozen;
using JsonExpressions.NET.CSharp.Compiling;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace JsonExpressions.NET.CSharp.Functions;

/// <summary>
/// Finds the return types of functions, which a method needs and a lambda usually does not have.
/// </summary>
/// <remarks>
/// C# finds them, one group of functions after the other: first those that call no other one, then those that call only
/// functions whose type is known.
/// </remarks>
internal static class ReturnTypeFinder
{
    /// <summary>
    /// Groups the functions so that each comes after those that it calls and whose type C# has to find.
    /// </summary>
    /// <exception cref="InvalidOperationException">Functions without a return type call each other.</exception>
    public static List<List<FunctionLambda>> GroupByCalls(
        CSharpCompilation compilation,
        List<FunctionLambda> lambdas)
    {
        List<FunctionLambda> untyped = lambdas.FindAll(lambda => lambda.Syntax.ReturnType is null);
        FrozenSet<string> names = untyped
            .Select(lambda => lambda.Name)
            .ToFrozenSet(StringComparer.Ordinal);
        Dictionary<string, List<string>> calls = untyped
            .ToDictionary(
                lambda => lambda.Name,
                lambda => FindCalls(compilation, lambda, names));
        List<List<FunctionLambda>> groups = [];
        while (calls.Count > 0)
        {
            List<FunctionLambda> group = untyped
                .FindAll(lambda => calls.TryGetValue(lambda.Name, out List<string>? called)
                    && !called.Exists(calls.ContainsKey));

            if (group.Count == 0)
            {
                throw CreateNoReturnTypeException(untyped, FindCycle(calls));
            }

            groups.Add(group);
            group.ForEach(lambda => calls.Remove(lambda.Name));
        }

        // The functions with a return type come last: others can call them without waiting for them.
        groups.Add([.. lambdas.Except(untyped)]);

        return groups;
    }

    /// <summary>
    /// Finds the return type of a function. The functions that it calls have theirs.
    /// </summary>
    /// <exception cref="InvalidOperationException">The function does not compile, or its type has no name.</exception>
    public static TypeSyntax Find(
        CSharpCompilation compilation,
        FunctionLambda lambda)
    {
        SemanticModel semanticModel = compilation.GetSemanticModel(lambda.File);
        CompileError? compileError = ObjectMembers.FindUse(semanticModel, lambda.Identifiers, lambda.Syntax)
            ?? CompileError.FromFirst(semanticModel.GetDiagnostics());

        if (compileError is not null)
        {
            throw FunctionErrors.CreateRefusedException(lambda.Name, compileError);
        }

        if (lambda.Syntax.ReturnType is not null)
        {
            return lambda.Syntax.ReturnType;
        }

        ITypeSymbol type = ((IMethodSymbol)semanticModel.GetSymbolInfo(lambda.Syntax).Symbol!).ReturnType;

        if (type.SpecialType == SpecialType.System_Void)
        {
            // ParseTypeName does not read it.
            return SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword));
        }

        if (HasNoName(type))
        {
            throw FunctionErrors.CreateRefusedException(
                lambda.Name,
                CompileError.At(
                    lambda.Syntax,
                    "The function returns a type without a name, such as an anonymous type, which only the function "
                    + "itself can use. Write object before the parameters, as in object "
                    + $"({nameof(JsonExpressionValue)} order) => new {{ order.id }}. If the expression reads the "
                    + "properties, return a tuple or a class instead."));
        }

        return SyntaxFactory.ParseTypeName(TypeNames.Write(type));
    }

    private static List<string> FindCalls(
        CSharpCompilation compilation,
        FunctionLambda lambda,
        FrozenSet<string> names)
    {
        SemanticModel semanticModel = compilation.GetSemanticModel(lambda.File);
        IEnumerable<string> calls = NameFinder
            .FindMethodUses(
                semanticModel,
                lambda.Identifiers,
                lambda.Syntax,
                names,
                method => method.MethodKind == MethodKind.Ordinary
                    && method.ContainingType.Name.StartsWith(SourceNames.FunctionClassPrefix, StringComparison.Ordinal))
            .Select(use => use.Identifier.ValueText)
            .Distinct();

        return [.. calls];
    }

    // Each function calls at least one of the others or itself, so following the calls always comes back to one.
    private static List<string> FindCycle(Dictionary<string, List<string>> calls)
    {
        List<string> path = [];
        string name = calls.Keys
            .Order(StringComparer.Ordinal)
            .First();
        while (!path.Contains(name))
        {
            path.Add(name);
            name = calls[name].First(calls.ContainsKey);
        }

        return path[path.IndexOf(name)..];
    }

    private static InvalidOperationException CreateNoReturnTypeException(
        List<FunctionLambda> lambdas,
        List<string> cycle)
    {
        CompileError compileError = CompileError.At(
            lambdas.Find(lambda => lambda.Name == cycle[0])!.Syntax,
            "C# cannot find the return type of functions that call themselves or each other: "
            + $"{string.Join(", ", cycle)}. Write the type before the parameters, such as int (int n) => n.");

        return FunctionErrors.CreateRefusedException(cycle[0], compileError);
    }

    private static bool HasNoName(ITypeSymbol? type)
    {
        return type switch
        {
            IArrayTypeSymbol array => HasNoName(array.ElementType),
            INamedTypeSymbol named => named.IsAnonymousType
                || named.TypeArguments
                    .Append(named.ContainingType)
                    .Any(HasNoName),
            _ => false,
        };
    }
}
