namespace CallTrail.Core.Model;

/// <summary>
/// The HTTP endpoint a call tree starts from, shown on the root node.
/// </summary>
/// <param name="HttpMethod">The HTTP method, such as <c>GET</c>.</param>
/// <param name="RouteTemplate">The route template, such as <c>/api/orders/{id}</c>.</param>
public sealed record EndpointInfo(string HttpMethod, string RouteTemplate);
