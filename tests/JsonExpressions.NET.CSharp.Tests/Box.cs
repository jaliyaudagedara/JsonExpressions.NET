namespace JsonExpressions.NET.CSharp.Tests;

public class Box<T>
{
    public T? Value { get; init; }

    // The tests need a generic type inside a generic type.
    public class Inner<TOther>
    {
        public T? First { get; init; }

        public TOther? Second { get; init; }
    }
}
