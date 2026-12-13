namespace CallTrail.Core.Model;

/// <summary>
/// The outgoing call tree of one method. Renderers turn it into text, Mermaid or a tree view.
/// </summary>
/// <param name="Root">The method the tree starts from.</param>
/// <param name="Endpoint">The HTTP endpoint the root method handles, if any.</param>
public sealed record CallTree(CallNode Root, EndpointInfo? Endpoint = null);
