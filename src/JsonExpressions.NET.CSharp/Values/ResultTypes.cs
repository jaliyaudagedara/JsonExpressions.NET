using System.Collections;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;
using JsonExpressions.NET.CSharp.Compiling;

namespace JsonExpressions.NET.CSharp.Values;

/// <summary>
/// What <see cref="ResultWriter"/> has to know about the type of a value.
/// </summary>
internal static class ResultTypes
{
    // Weak, because the assembly of an expression is unloaded.
    private static readonly ConditionalWeakTable<Type, Type> _typesWithNames = new();

    // Type.IsCollectible is also true for types that an app can unload, and for a generic class of the app that holds an
    // anonymous type.
    public static bool IsMadeByExpression(Type type)
    {
        return AssemblyLoader.HasLoaded(type.Assembly);
    }

    // For an array, the arguments are those of the type of its items.
    public static bool HoldsTypeMadeByExpression(Type type)
    {
        return IsMadeByExpression(type) || type.GetGenericArguments().Any(HoldsTypeMadeByExpression);
    }

    // Otherwise only System.Text.Json can write it, or it is declared as something else.
    public static bool IsList(Type type)
    {
        return type.IsAssignableTo(typeof(IEnumerable))
            && !type.IsVariableBoundArray
            && !HasOwnConverter(type)
            && !HasNames(type);
    }

    public static bool IsDictionary(Type type)
    {
        return IsList(type)
            && (type.IsAssignableTo(typeof(IDictionary))
                || type.GetInterfaces()
                    .Prepend(type)
                    .Any(contract => IsGeneric(contract, typeof(IDictionary<,>))
                        || IsGeneric(contract, typeof(IReadOnlyDictionary<,>))));
    }

    /// <summary>
    /// Finds the type to write a value by when it has no declared type. As in System.Text.Json, it is the base class or
    /// interface whose <see cref="JsonDerivedTypeAttribute"/> gives names to its subclasses. When there is none, or
    /// several that are not related, it is the class of the value.
    /// </summary>
    public static Type FindTypeWithNames(Type type)
    {
        return _typesWithNames.GetValue(type, FindMostDerivedTypeWithNames);
    }

    public static Type? FindItemType(Type sequenceType)
    {
        return FindDeclaredType(FindEnumerated(sequenceType));
    }

    // A generic dictionary is a sequence of KeyValuePair<TKey, TValue>.
    public static Type? FindValueType(Type dictionaryType)
    {
        Type? pairType = FindEnumerated(dictionaryType);

        return pairType is not null && IsGeneric(pairType, typeof(KeyValuePair<,>))
            ? FindDeclaredType(pairType.GetGenericArguments()[1])
            : null;
    }

    /// <summary>
    /// Gives the type that a value is written by, or <see langword="null"/> when it is declared as an object and so has
    /// none.
    /// </summary>
    public static Type? FindDeclaredType(Type? type)
    {
        return type is null || type == typeof(object) ? null : Nullable.GetUnderlyingType(type) ?? type;
    }

    public static bool IsGeneric(Type type, Type definition)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == definition;
    }

    private static Type FindMostDerivedTypeWithNames(Type type)
    {
        Type[] candidates =
        [
            .. GetBaseTypes(type)
                .Where(HasNames)
                .Take(1),
            .. type.GetInterfaces().Where(HasNames),
        ];

        return Array.Find(candidates, candidate => Array.TrueForAll(candidates, candidate.IsAssignableTo)) ?? type;
    }

    // The type itself is the first.
    private static IEnumerable<Type> GetBaseTypes(Type type)
    {
        for (Type? current = type; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    private static bool HasNames(Type type)
    {
        return type.IsDefined(typeof(JsonDerivedTypeAttribute), inherit: false);
    }

    private static bool HasOwnConverter(Type type)
    {
        return type.IsDefined(typeof(JsonConverterAttribute), inherit: false);
    }

    private static Type? FindEnumerated(Type type)
    {
        Type? contract = IsGeneric(type, typeof(IEnumerable<>))
            ? type
            : Array.Find(type.GetInterfaces(), candidate => IsGeneric(candidate, typeof(IEnumerable<>)));

        return contract?.GetGenericArguments()[0];
    }
}
