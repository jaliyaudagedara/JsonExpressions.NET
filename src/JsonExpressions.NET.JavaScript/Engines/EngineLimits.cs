using Jint;
using Jint.Constraints;

namespace JsonExpressions.NET.JavaScript.Engines;

/// <summary>
/// Checks the time and memory limits of an engine for each value that is read or written. Jint checks them only when
/// the system clock has ticked, about every 16 ms, and every 10,000 items of one array or object.
/// </summary>
internal sealed class EngineLimits
{
    private readonly OperationDeadlineConstraint _deadlineConstraint;

    private readonly MemoryLimitConstraint? _memoryLimitConstraint;

    public EngineLimits(Engine engine, OperationDeadlineConstraint deadlineConstraint)
    {
        _deadlineConstraint = deadlineConstraint;
        _memoryLimitConstraint = engine.Constraints.Find<MemoryLimitConstraint>();
    }

    public void Check()
    {
        _deadlineConstraint.Check();
        _memoryLimitConstraint?.Check();
    }
}
