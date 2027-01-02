using System.Text.Json;
using JsonExpressions.NET.CSharp.Values;

namespace JsonExpressions.NET.CSharp;

/// <summary>
/// The methods of <see cref="JsonExpressionValue"/>.
/// </summary>
// Extensions, so that a value that is null gives an error with the name of the method.
public static class JsonExpressionValueExtensions
{
    /// <summary>
    /// Gives the name and value of each property of an object, in their order.
    /// </summary>
    /// <exception cref="InvalidOperationException">The value is null or missing, or is not an object.</exception>
    public static IEnumerable<KeyValuePair<string, JsonExpressionValue?>> GetProperties(this JsonExpressionValue? value)
    {
        return JsonExpressionValue.RequireBeforeCall(value, nameof(GetProperties)).ReadProperties();
    }

    /// <summary>
    /// Reads the value as a .NET type with System.Text.Json. Property names match without looking at upper and lower
    /// case.
    /// </summary>
    /// <typeparam name="T">The type, such as <see cref="DateTimeOffset"/> or a class of the app.</typeparam>
    /// <returns>The .NET value, never <see langword="null"/>.</returns>
    /// <exception cref="InvalidOperationException">The value is null or missing.</exception>
    /// <exception cref="JsonException">The value does not fit <typeparamref name="T"/>.</exception>
    public static T To<T>(this JsonExpressionValue? value)
    {
        value = JsonExpressionValue.RequireBeforeCall(value, nameof(To));

        return value.Node.Deserialize<T>(JsonOptions.Read)
            ?? throw new JsonException($"The converter of '{typeof(T)}' gave null.");
    }
}
