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
    /// <summary>
    /// Whether System.Text.Json would write the values of a type, but not as anything useful.
    /// </summary>
    public static bool IsTupleOrTask(Type type)
    {
        return type.IsAssignableTo(typeof(ITuple)) || IsTask(type);
    }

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

    // Otherwise it has a converter of its own, or is declared as something else.
    public static bool IsList(Type type)
    {
        return type.IsAssignableTo(typeof(IEnumerable)) && !HasOwnConverter(type);
    }

    public static bool IsGenericDictionary(Type type)
    {
        return type.GetInterfaces().Any(
            contract => IsGeneric(contract, typeof(IDictionary<,>))
                || IsGeneric(contract, typeof(IReadOnlyDictionary<,>)));
    }

    public static Type? FindItemType(Type sequenceType)
    {
        return IgnoreTypeOfDotNet(FindEnumerated(sequenceType));
    }

    // A generic dictionary is a sequence of KeyValuePair<TKey, TValue>.
    public static Type? FindValueType(Type dictionaryType)
    {
        Type? pairType = FindEnumerated(dictionaryType);

        return pairType is not null && IsGeneric(pairType, typeof(KeyValuePair<,>))
            ? IgnoreTypeOfDotNet(pairType.GetGenericArguments()[1])
            : null;
    }

    // System.Text.Json writes {} for a value that is declared as a type of the core library, such as IComparable or
    // ValueType. Null means that the value is written by its own class.
    public static Type? IgnoreTypeOfDotNet(Type? declaredType)
    {
        return declaredType?.Assembly == typeof(object).Assembly && !declaredType.IsAssignableTo(typeof(IEnumerable))
            ? null
            : declaredType;
    }

    public static bool IsTask(Type type)
    {
        return type.IsAssignableTo(typeof(Task)) || type == typeof(ValueTask) || IsGeneric(type, typeof(ValueTask<>));
    }

    public static bool IsGeneric(Type type, Type definition)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == definition;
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
