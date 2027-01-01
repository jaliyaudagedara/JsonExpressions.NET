using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace JsonExpressions.NET.Analyzers;

/// <summary>
/// Reports a string that is passed as a node, because C# converts it, and JSON text would silently stay text.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class StringAsNodeAnalyzer : DiagnosticAnalyzer
{
    private static readonly DiagnosticDescriptor _rule = new(
        id: "JSONEXPR001",
        title: "A string can be JSON or plain text",
        messageFormat: "A string can be JSON or plain text. Use {0} for JSON text, or {1} for plain text.",
        category: "Usage",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <inheritdoc/>
    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [_rule];

    /// <inheritdoc/>
    public override void Initialize(AnalysisContext context)
    {
        if (context is null)
        {
            throw new ArgumentNullException(nameof(context));
        }

        // The code of a Razor file is generated code.
        context.ConfigureGeneratedCodeAnalysis(
            GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(CheckArgument, OperationKind.Argument);
    }

    private static void CheckArgument(OperationAnalysisContext operationAnalysisContext)
    {
        IArgumentOperation argument = (IArgumentOperation)operationAnalysisContext.Operation;

        if (argument.Parameter is not { Name: "node", ContainingSymbol: IMethodSymbol method })
        {
            return;
        }

        (string ForJson, string ForText)? methods = (method.ContainingType.ToDisplayString(), method.Name) switch
        {
            ("JsonExpressions.NET.ExpressionContext", "WithNode") => ("WithJson", "WithString"),
            ("JsonExpressions.NET.JsonExpressionEvaluator", "EvaluateNode") => ("EvaluateJson", "EvaluateString"),
            _ => null,
        };

        if (methods is not (string forJson, string forText))
        {
            return;
        }

        IEnumerable<IOperation> strings = Values(argument.Value)
            .Where(value => IsConvertedString(value) || IsLocalWithAString(value));

        foreach (IOperation text in strings)
        {
            operationAnalysisContext.ReportDiagnostic(Diagnostic.Create(
                _rule,
                text.Syntax.GetLocation(),
                forJson,
                forText));
        }
    }

    // In node ?? "John Doe" and in flag ? "John Doe" : node, C# converts only the string inside.
    private static IEnumerable<IOperation> Values(IOperation value)
    {
        return value switch
        {
            IConditionalOperation { WhenFalse: not null } conditional =>
                Values(conditional.WhenTrue).Concat(Values(conditional.WhenFalse)),
            ICoalesceOperation coalesce when IsString(coalesce.Value) =>
                Values(coalesce.WhenNull).Prepend(coalesce.Value),
            ICoalesceOperation coalesce => Values(coalesce.Value).Concat(Values(coalesce.WhenNull)),
            ISwitchExpressionOperation choice => choice.Arms.SelectMany(arm => Values(arm.Value)),
            IConversionOperation { OperatorMethod: null } conversion => Values(conversion.Operand),
            _ => [value],
        };
    }

    // A cast, as in (JsonNode)"John Doe", is on purpose, so it is not reported.
    private static bool IsConvertedString(IOperation value)
    {
        return IsString(value) || (value is IConversionOperation { IsImplicit: true } conversion && IsString(conversion.Operand));
    }

    // As in JsonNode customer = "{}"; with WithNode("customer", customer) after it. The variable must get nothing but
    // strings, so that correct code is never reported.
    private static bool IsLocalWithAString(IOperation value)
    {
        if (value is not ILocalReferenceOperation { Local: ILocalSymbol local })
        {
            return false;
        }

        // A variable that an out argument, a pattern or a deconstruction declares already has a value.
        if (local.DeclaringSyntaxReferences[0].GetSyntax() is not VariableDeclaratorSyntax)
        {
            return false;
        }

        IOperation body = value;

        while (body.Parent is not null)
        {
            body = body.Parent;
        }

        List<IOperation> assigned = [];

        foreach (IOperation operation in body.Descendants())
        {
            if (operation is IVariableDeclaratorOperation declarator
                && SymbolEqualityComparer.Default.Equals(declarator.Symbol, local)
                && declarator.GetVariableInitializer() is IVariableInitializerOperation initializer)
            {
                assigned.Add(initializer.Value);
            }
            else if (operation is ILocalReferenceOperation reference
                && SymbolEqualityComparer.Default.Equals(reference.Local, local))
            {
                if (reference.Parent is ISimpleAssignmentOperation { IsRef: false } assignment
                    && assignment.Target == reference)
                {
                    assigned.Add(assignment.Value);
                }
                else if (CanChange(reference))
                {
                    return false;
                }
            }
        }

        return assigned.Count > 0 && assigned.All(IsStringOrNull);
    }

    private static bool IsStringOrNull(IOperation value)
    {
        IOperation[] values = [.. Values(value)];

        return values.Any(IsConvertedString)
            && values.All(part => IsConvertedString(part) || part.ConstantValue is { HasValue: true, Value: null });
    }

    // ??=, a deconstruction, ref and out can give the variable a value that is not visible here.
    private static bool CanChange(ILocalReferenceOperation reference)
    {
        return reference.Parent switch
        {
            ISimpleAssignmentOperation { IsRef: true } => true,
            IAssignmentOperation assignment => assignment.Target == reference,
            IArgumentOperation argument => argument.Parameter?.RefKind is not (RefKind.None or RefKind.In),
            IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol.IsRef: true } } => true,
            ITupleOperation or IAddressOfOperation => true,
            _ => false,
        };
    }

    private static bool IsString(IOperation value)
    {
        return value.Type?.SpecialType == SpecialType.System_String;
    }
}
