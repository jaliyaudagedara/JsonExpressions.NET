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
internal static class FunctionCompiler
{
    /// <summary>
    /// Compiles functions to a class that derives from the class of the functions that the language has. So they can
    /// call those, and what is compiled stays as it is.
    /// </summary>
    /// <exception cref="InvalidOperationException">C# cannot use a function.</exception>
    public static CompiledFunctions Compile(
        IReadOnlyList<CSharpFunction> functions,
        CompiledFunctions existing,
        LibraryTypes libraries,
        CompilationScope scope)
    {
        if (functions.Count == 0)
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
            throw BuilderErrors.CreateRefusedException(
                CSharpExpressionLanguage.LanguageName,
                LanguageMessages.FunctionKind,
                function.Name,
                LanguageMessages.FunctionHasNoText);
        }

        ParsedExpression expression = ExpressionParser.ParseExpression(function.Text);

        return expression.Error is null
            ? expression
            : throw CreateRefusedException(function.Name, expression.Error);
    }

    private static CompiledFunctions CompileOnThisThread(
        IReadOnlyList<CSharpFunction> functions,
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

            lambdas.Add(lambda ?? throw CreateRefusedException(name, error!));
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

        foreach (FunctionLambda lambda in ReturnTypeFinder.OrderByCalls(compilation, lambdas))
        {
            (TypeSyntax? returnType, CompileError? error) = ReturnTypeFinder.Find(compilation, lambda);

            if (returnType is null)
            {
                throw CreateRefusedException(lambda.Name, error!);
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
                return CreateRefusedException(name, error);
            }
        }

        return new InvalidOperationException(
            $"{CSharpExpressionLanguage.LanguageName} cannot use the functions.",
            CompileError.FromFirst(diagnostics, _ => null)!.ToException());
    }

    private static InvalidOperationException CreateRefusedException(string name, CompileError error)
    {
        return BuilderErrors.CreateRefusedException(
            CSharpExpressionLanguage.LanguageName,
            LanguageMessages.FunctionKind,
            name,
            error.ToException());
    }
}
