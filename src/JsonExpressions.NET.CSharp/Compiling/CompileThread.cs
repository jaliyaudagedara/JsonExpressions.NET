namespace JsonExpressions.NET.CSharp.Compiling;

/// <summary>
/// Runs Roslyn on a thread of its own with a large stack, because it uses more stack the longer the text is.
/// </summary>
internal static class CompileThread
{
    // AssemblyLoader makes the machine code on this thread too, because that needs as much stack as Roslyn.
    private const int StackSize = 16 * 1024 * 1024;

    public static T Run<T>(Func<T> function)
    {
        // A task, because it passes on an exception unchanged.
        Task<T> task = new(function);
        Thread thread = new(() => task.RunSynchronously(TaskScheduler.Default), StackSize)
        {
            IsBackground = true,
            Name = "JsonExpressions.NET.CSharp compile",
        };
        thread.Start();

        // Not Thread.Join, for which the thread pool adds threads only slowly. The evaluation's time limit is then late.
        return task.GetAwaiter().GetResult();
    }
}
