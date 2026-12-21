using System.Buffers;
using System.Text;

namespace JsonExpressions.NET;

/// <summary>
/// The position of a walk over a document, starting at the node the walk began with.
/// </summary>
internal sealed class WalkPath
{
    private static readonly SearchValues<char> _bracketedCharacters =
        SearchValues.Create(" \"'()./[\\]\b\t\n\f\r\u0085\u2028\u2029");

    private readonly List<(string? Name, int Index)> _steps = [];

    /// <summary>
    /// Gets the number of objects and arrays that hold the current node.
    /// </summary>
    public int Depth => _steps.Count;

    public void Enter(string name)
    {
        _steps.Add((name, Index: 0));
    }

    public void Enter(int index)
    {
        _steps.Add((Name: null, index));
    }

    public void Leave()
    {
        _steps.RemoveAt(_steps.Count - 1);
    }

    /// <summary>
    /// Returns the path in the format of JsonNode.GetPath() in .NET 10, on every runtime.
    /// </summary>
    public override string ToString()
    {
        // GetPath() itself looks a node up in its parent, and fails when threads that share a freshly parsed
        // document each hold their own copy of the same child.
        StringBuilder path = new("$");
        foreach ((string? name, int index) in _steps)
        {
            if (name is null)
            {
                path.Append('[').Append(index).Append(']');
            }
            else if (name.AsSpan().ContainsAny(_bracketedCharacters))
            {
                path.Append("['").Append(name).Append("']");
            }
            else
            {
                path.Append('.').Append(name);
            }
        }

        return path.ToString();
    }
}
