namespace JsonExpressions.NET.JavaScript.Tests;

/// <summary>
/// Tests that first measure how long work takes on this machine. They run while no other test of this project runs, so
/// that the measurement and the test see the same machine as far as the project can arrange it.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class MeasuredTime
{
    public const string Name = "Measured time";
}
