using System.Collections.Immutable;

namespace CallTrail.Core.Model;

/// <summary>
/// A method in the call tree, with the calls it makes.
/// </summary>
/// <param name="Id">Stable identifier of this node.</param>
/// <param name="ContainingType">Display name of the type that declares the method, such as <c>OrderService</c>.</param>
/// <param name="DisplayName">Display name of the method with parameter types, such as <c>GetOrder(int)</c>.</param>
/// <param name="Location">Where the method is declared, or <see langword="null"/> when it is not in source.</param>
/// <param name="Flags">Facts that explain why the node is not (fully) expanded.</param>
/// <param name="Children">The calls this method makes, in source order.</param>
public sealed record CallNode(
    NodeId Id,
    string ContainingType,
    string DisplayName,
    SourceLocation? Location,
    NodeFlags Flags,
    ImmutableArray<CallEdge> Children)
{
    /// <summary>The calls this method makes, in source order. Never a default array.</summary>
    public ImmutableArray<CallEdge> Children { get; init; } =
        Children.IsDefault ? ImmutableArray<CallEdge>.Empty : Children;

    /// <summary>The type and method together, such as <c>OrderService.GetOrder(int)</c>.</summary>
    public string FullName => ContainingType + "." + DisplayName;
}
