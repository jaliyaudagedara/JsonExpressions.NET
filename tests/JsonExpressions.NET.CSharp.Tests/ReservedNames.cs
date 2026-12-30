namespace JsonExpressions.NET.CSharp.Tests;

/// <summary>
/// The names that neither a function nor a library can have.
/// </summary>
public static class ReservedNames
{
    public static TheoryData<string> All =>
        ["Equals", "ReferenceEquals", "ToString", "GetHashCode", "GetType", "MemberwiseClone", "Finalize"];
}
