namespace JsonExpressions.NET.Samples.CSharp.Services;

/// <summary>
/// An ordinary class of this app. It is public, so that expressions can use it.
/// </summary>
public static class ParcelsHelper
{
    private const int ItemsPerParcel = 2;

    /// <summary>
    /// Counts the parcels that an order needs.
    /// </summary>
    public static decimal Count(decimal quantity)
    {
        return Math.Ceiling(quantity / ItemsPerParcel);
    }

    /// <summary>
    /// Writes the label of a parcel.
    /// </summary>
    public static string CreateLabel(decimal orderId, string customerName)
    {
        ArgumentNullException.ThrowIfNull(customerName);

        return $"{orderId} / {customerName.ToUpperInvariant()}";
    }
}
