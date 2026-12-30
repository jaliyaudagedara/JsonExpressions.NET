using System.Runtime.CompilerServices;

namespace JsonExpressions.NET.Tests;

/// <summary>
/// Finds what stays in memory.
/// </summary>
internal static class GarbageCollection
{
    /// <summary>
    /// Counts what is still in memory when nothing more is released.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static int CountAlive(params IReadOnlyCollection<WeakReference> references)
    {
        // Three are usually enough. On a busy computer, another thread can keep something for a moment longer.
        for (int attempt = 1; attempt <= 10 && references.Any(reference => reference.IsAlive); attempt++)
        {
            if (attempt > 3)
            {
                Thread.Sleep(TimeSpan.FromMilliseconds(250));
            }

            Collect();
        }

        return references.Count(reference => reference.IsAlive);
    }

    public static void Collect()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
    }
}
