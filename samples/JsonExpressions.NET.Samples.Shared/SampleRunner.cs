namespace JsonExpressions.NET.Samples.Shared;

/// <summary>
/// Runs every sample, or only the one named on the command line.
/// </summary>
public sealed class SampleRunner
{
    private readonly OrderedDictionary<string, Func<Task>> _samples = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Adds a sample. The samples run in the order they are added.
    /// </summary>
    public SampleRunner Add(string name, Action run)
    {
        return Add(
            name,
            () =>
            {
                run();

                return Task.CompletedTask;
            });
    }

    /// <summary>
    /// Adds an asynchronous sample.
    /// </summary>
    public SampleRunner Add(string name, Func<Task> runAsync)
    {
        _samples.Add(name, runAsync);

        return this;
    }

    /// <summary>
    /// Runs the sample that the first argument names, or all of them when there is none.
    /// </summary>
    public async Task<int> RunAsync(string[] args)
    {
        ArgumentNullException.ThrowIfNull(args);

        if (args.Length > 0 && !_samples.ContainsKey(args[0]))
        {
            Console.WriteLine($"There is no sample named '{args[0]}'. Use one of: {string.Join(", ", _samples.Keys)}.");

            return 1;
        }

        IEnumerable<string> names = args.Length == 0 ? _samples.Keys : [args[0]];

        foreach (string name in names)
        {
            await _samples[name]();
        }

        return 0;
    }
}
