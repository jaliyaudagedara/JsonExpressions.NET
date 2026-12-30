// The types of an app in namespaces of their own, one of which has the name of a type that every expression knows.
namespace Shop
{
    public sealed record Parcel(decimal Weight);

    public sealed class Regex;
}

namespace Shop.Sales
{
    public static class Sale
    {
        public const int Percent = 10;
    }
}
