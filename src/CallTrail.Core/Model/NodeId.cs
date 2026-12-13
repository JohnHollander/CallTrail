namespace CallTrail.Core.Model;

/// <summary>
/// A stable identifier for a node in a <see cref="CallTree"/>.
/// The same input always produces the same IDs, so output can be compared between runs.
/// </summary>
/// <param name="Value">The identifier text.</param>
public readonly record struct NodeId(string Value)
{
    /// <inheritdoc />
    public override string ToString() => Value;
}
