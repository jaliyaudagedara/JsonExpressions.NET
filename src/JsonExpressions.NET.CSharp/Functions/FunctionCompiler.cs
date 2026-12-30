using System.Collections.Frozen;
using System.Collections.Immutable;
using JsonExpressions.NET.CSharp.Compiling;
using JsonExpressions.NET.CSharp.Libraries;
using JsonExpressions.NET.CSharp.Parsing;
using JsonExpressions.NET.Shared;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace JsonExpressions.NET.CSharp.Functions;

/// <summary>
/// Compiles functions to one class, in which each function made from text is a method and each delegate is a field.
/// </summary>
/// <remarks>
/// A method needs a return type, which a lambda usually does not have. C# finds it, one function after the other: first
/// those that call no other one, then those that call only functions whose type is known.
/// </remarks>
internal static class FunctionCompiler
{
    /// <summary>
    /// Compiles functions to a class that derives from the class of the functions that the language has. So they can
    /// call those, and what is compiled stays as it is.
    /// </summary>
    /// <exception cref="InvalidOperationException">C# cannot use a function.</exception>
    public static CompiledFunctions Compile(
        CSharpFunction[] functions,
        CompiledFunctions existing,
        LibraryTypes libraries,
        CompilationScope scope)
    {
        if (functions.Length == 0)
        {
            return existing;
        }

        Dictionary<string, ParsedExpression> texts = functions
            .Where(function => function.Delegate is null)
            .ToDictionary(function => function.Name, Parse);

        return CompileThread.Run(() => CompileOnThisThread(functions, texts, existing, libraries, scope));
    }

    private static ParsedExpression Parse(CSharpFunction function)
    {
        if (string.IsNullOrWhiteSpace(function.Text))
        {
            throw CodeErrors.CreateRefusedException(
                LanguageMessages.FunctionKind,
                function.Name,
                LanguageMessages.FunctionHasNoText);
        }

        ParsedExpression expression = ParsedExpression.ParseExpression(function.Text);

        return expression.Error is null
            ? expression
            : throw CodeErrors.CreateRefusedException(LanguageMessages.FunctionKind, function.Name, expression.Error);
    }

    private static CompiledFunctions CompileOnThisThread(
        CSharpFunction[] functions,
        Dictionary<string, ParsedExpression> texts,
        CompiledFunctions existing,
        LibraryTypes libraries,
        CompilationScope scope)
    {
        List<FunctionLambda> lambdas = [];
        foreach ((string name, ParsedExpression expression) in texts)
        {
            (FunctionLambda? lambda, CompileError? error) = FunctionLambda.Create(
                name,
                expression,
                existing.NextClassName,
                libraries.Directives,
                scope);

            lambdas.Add(lambda
                ?? throw CodeErrors.CreateRefusedException(LanguageMessages.FunctionKind, name, error!));
        }

        // Until C# has found the return type of a method, it has that of the data.
        Dictionary<string, SyntaxTree> files = lambdas.ToDictionary(
            lambda => lambda.Name,
            lambda => lambda.CreateMethodFile(
                lambda.Syntax.ReturnType ?? SyntaxFactory.ParseTypeName(SourceNames.JsonExpressionValueType)));
        string properties = GeneratedSource.CreateProperties(
            texts.Values.SelectMany(text => text.PropertyNames).Distinct());
        CSharpFunction[] delegates = [.. functions.Where(function => function.Delegate is not null)];

        foreach ((string name, SyntaxTree file) in DelegateFunctions.CreateFieldFiles(delegates, existing))
        {
            files.Add(name, file);
        }

        CSharpCompilation compilation = CompilationFactory.Create(
            $"{SourceNames.FunctionsAssemblyName}{existing.Assemblies.Length}",
            [
                CompilationFactory.Parse(properties),
                DelegateFunctions.CreateClassFile(existing),
                .. lambdas.Select(lambda => lambda.File),
                .. files.Values,
            ],
            scope,
            [
                .. libraries.Assemblies,
                .. delegates.SelectMany(function => TypeNames.FindAssemblies(function.Delegate!.GetType())),
            ],
            existing.References);

        foreach (FunctionLambda lambda in OrderByCalls(compilation, lambdas))
        {
            (TypeSyntax? returnType, CompileError? error) = FindReturnType(compilation, lambda);

            if (returnType is null)
            {
                throw CodeErrors.CreateRefusedException(LanguageMessages.FunctionKind, lambda.Name, error!);
            }

            SyntaxTree file = lambda.CreateMethodFile(returnType);
            compilation = compilation.ReplaceSyntaxTree(files[lambda.Name], file);
            files[lambda.Name] = file;
        }

        (byte[]? image, ImmutableArray<Diagnostic> diagnostics) = CompilationFactory.Emit(
            compilation.RemoveSyntaxTrees(lambdas.Select(lambda => lambda.File)));

        return image is null
            ? throw CreateException(diagnostics, files)
            : new CompiledFunctions(
                [.. existing.Names, .. functions.Select(function => function.Name)],
                [.. existing.Assemblies, AssemblyLoader.Load(image, existing.Assemblies)],
                [.. existing.References, MetadataReference.CreateFromImage(image)],
                [.. existing.Delegates, .. delegates.Select(function => function.Delegate!)]);
    }

    // C# finds some errors only when it writes the assembly. Their positions are not those of the text.
    private static InvalidOperationException CreateException(
        ImmutableArray<Diagnostic> diagnostics,
        Dictionary<string, SyntaxTree> files)
    {
        foreach ((string name, SyntaxTree file) in files)
        {
            CompileError? error = CompileError.FromFirst(
                diagnostics.Where(diagnostic => diagnostic.Location.SourceTree == file),
                _ => null);

            if (error is not null)
            {
                return CodeErrors.CreateRefusedException(LanguageMessages.FunctionKind, name, error);
            }
        }

        return CodeErrors.CreateRefusedFunctionsException(CompileError.FromFirst(diagnostics, _ => null)!);
    }

    // The functions with a return type come last: others can call them without waiting for them.
    private static List<FunctionLambda> OrderByCalls(
        CSharpCompilation compilation,
        List<FunctionLambda> lambdas)
    {
        List<FunctionLambda> untyped = lambdas.FindAll(lambda => lambda.Syntax.ReturnType is null);
        FrozenSet<string> names = untyped.Select(lambda => lambda.Name).ToFrozenSet(StringComparer.Ordinal);
        Dictionary<string, List<string>> calls = untyped.ToDictionary(
            lambda => lambda.Name,
            lambda => FindCalls(compilation, lambda, names));
        List<FunctionLambda> ordered = [];
        while (calls.Count > 0)
        {
            FunctionLambda? next = untyped.Find(
                lambda => calls.TryGetValue(lambda.Name, out List<string>? called)
                    && !called.Exists(calls.ContainsKey));

            if (next is null)
            {
                throw CreateNoReturnTypeException(untyped, FindCycle(calls));
            }

            ordered.Add(next);
            calls.Remove(next.Name);
        }

        return [.. ordered, .. lambdas.Except(untyped)];
    }

    private static List<string> FindCalls(
        CSharpCompilation compilation,
        FunctionLambda lambda,
        FrozenSet<string> names)
    {
        SemanticModel model = compilation.GetSemanticModel(lambda.File);
        IEnumerable<string> calls = NameFinder
            .FindMethodUses(
                model,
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
        string name = calls.Keys.Order(StringComparer.Ordinal).First();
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
        CompileError error = CompileError.At(
            lambdas.Find(lambda => lambda.Name == cycle[0])!.Syntax,
            $"C# cannot find the return type of functions that call themselves or each other: {string.Join(", ", cycle)}."
            + " Write the type before the parameters, such as int (int n) => n.");

        return CodeErrors.CreateRefusedException(LanguageMessages.FunctionKind, cycle[0], error);
    }

    private static (TypeSyntax? ReturnType, CompileError? Error) FindReturnType(
        CSharpCompilation compilation,
        FunctionLambda lambda)
    {
        SemanticModel model = compilation.GetSemanticModel(lambda.File);
        CompileError? error = ObjectMembers.FindUse(model, lambda.Identifiers, lambda.Syntax)
            ?? CompileError.FromFirst(model.GetDiagnostics());

        if (error is not null)
        {
            return (null, error);
        }

        if (lambda.Syntax.ReturnType is not null)
        {
            return (lambda.Syntax.ReturnType, null);
        }

        ITypeSymbol type = ((IMethodSymbol)model.GetSymbolInfo(lambda.Syntax).Symbol!).ReturnType;

        if (type.SpecialType == SpecialType.System_Void)
        {
            // ParseTypeName does not read it.
            return (SyntaxFactory.PredefinedType(SyntaxFactory.Token(SyntaxKind.VoidKeyword)), null);
        }

        return HasNoName(type)
            ? (null, CompileError.At(
                lambda.Syntax,
                "The function returns a type without a name, such as an anonymous type, which only the function itself "
                + $"can use. Write object before the parameters, as in object ({nameof(JsonExpressionValue)} order) => "
                + "new { order.id }. If the expression reads the properties, return a tuple or a class instead."))
            : (SyntaxFactory.ParseTypeName(TypeNames.Write(type)), null);
    }

    private static bool HasNoName(ITypeSymbol? type)
    {
        return type switch
        {
            IArrayTypeSymbol array => HasNoName(array.ElementType),
            INamedTypeSymbol named => named.IsAnonymousType
                || named.TypeArguments.Append(named.ContainingType).Any(HasNoName),
            _ => false,
        };
    }
}
