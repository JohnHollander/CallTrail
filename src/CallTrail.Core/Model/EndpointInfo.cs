namespace CallTrail.Core.Model;

/// <summary>
/// The HTTP endpoint a call tree starts from, shown on the root node.
/// </summary>
/// <param name="HttpMethod">The HTTP method, such as <c>GET</c>, or <c>ANY</c> when every method is accepted.</param>
/// <param name="RouteTemplate">
/// The route template, such as <c>/api/orders/{id}</c>. A part that is not known at compile time
/// is shown as the expression in angle brackets, such as <c>/&lt;prefix&gt;/orders</c>.
/// </param>
public sealed record EndpointInfo(string HttpMethod, string RouteTemplate);
