using Jint;
using Jint.Constraints;

namespace JsonExpressions.NET.JavaScript.Engines;

/// <summary>
/// Checks the deadline before every statement. Jint checks it only once in many statements.
/// </summary>
internal sealed class EveryStatementDeadline : Constraint
{
    private readonly OperationDeadlineConstraint _deadline;

    public EveryStatementDeadline(OperationDeadlineConstraint deadline)
    {
        _deadline = deadline;
    }

    public override void Check()
    {
        _deadline.Check();
    }

    // The language starts and ends the deadline, not each run of the engine.
    public override void Reset()
    {
    }
}
