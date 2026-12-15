using System.Collections.Immutable;
using CallTrail.Core.Model;
using Microsoft.CodeAnalysis;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Where a call tree starts: a method and the HTTP endpoints it handles.
/// </summary>
/// <param name="Method">The method, or the lambda that handles a minimal API endpoint.</param>
/// <param name="Endpoints">The endpoints the method handles. Empty when it is not an endpoint.</param>
public sealed record StartPoint(IMethodSymbol Method, ImmutableArray<EndpointInfo> Endpoints)
{
    /// <summary>The endpoints the method handles. Never a default array.</summary>
    public ImmutableArray<EndpointInfo> Endpoints { get; init; } =
        Endpoints.IsDefault ? ImmutableArray<EndpointInfo>.Empty : Endpoints;
}
