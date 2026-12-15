using System.Collections.Immutable;

namespace CallTrail.Core.Model;

/// <summary>
/// The outgoing call tree of one method. Renderers turn it into text, Mermaid or a tree view.
/// </summary>
/// <param name="Root">The method the tree starts from.</param>
/// <param name="Endpoints">
/// The HTTP endpoints the root method handles. Usually none or one, but a method can have several routes or HTTP methods.
/// </param>
public sealed record CallTree(CallNode Root, ImmutableArray<EndpointInfo> Endpoints = default)
{
    /// <summary>The HTTP endpoints the root method handles. Never a default array.</summary>
    public ImmutableArray<EndpointInfo> Endpoints { get; init; } =
        Endpoints.IsDefault ? ImmutableArray<EndpointInfo>.Empty : Endpoints;
}
