using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CallTrail.Core.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Finds HTTP endpoints in a solution's source: controller actions and minimal APIs.
/// </summary>
public static class EndpointLocator
{
    /// <summary>
    /// Finds the endpoint written as HTTP method and route, such as <c>GET /api/orders/{id}</c>.
    /// Case, outer slashes and parameter constraints are ignored.
    /// </summary>
    /// <param name="solution">The solution to search.</param>
    /// <param name="endpoint">HTTP method and route template, separated by a space.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The handler, with the matching endpoint.</returns>
    /// <exception cref="MethodLookupException">No endpoint, or more than one, matches.</exception>
    public static async Task<StartPoint> FindAsync(
        Solution solution,
        string endpoint,
        CancellationToken cancellationToken = default)
    {
        if (endpoint is null)
        {
            throw new ArgumentNullException(nameof(endpoint));
        }

        var parts = endpoint.Trim().Split(new[] { ' ' }, 2, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
        {
            throw new MethodLookupException(
                $"'{endpoint}' is not an endpoint. Write the HTTP method and the route, such as \"GET /api/orders/{{id}}\".");
        }

        var all = await FindAllAsync(solution, cancellationToken).ConfigureAwait(false);
        var matches = all.Where(e => Matches(e.Endpoints[0], parts[0], parts[1])).ToList();

        return matches.Count switch
        {
            1 => matches[0],
            0 when all.IsEmpty => throw new MethodLookupException(
                "No HTTP endpoints were found in the C# source of the solution."),
            0 => throw new MethodLookupException(
                $"No endpoint '{endpoint}' was found. The solution has these endpoints:\n" + Describe(all)),
            _ => throw new MethodLookupException(
                $"'{endpoint}' matches {matches.Count} endpoints. Start from the method instead:\n" + Describe(matches)),
        };
    }

    /// <summary>
    /// All endpoints in the solution, sorted by route, HTTP method and position. Each result has exactly one
    /// endpoint, so a method that handles several is returned several times.
    /// </summary>
    public static async Task<ImmutableArray<StartPoint>> FindAllAsync(
        Solution solution,
        CancellationToken cancellationToken = default)
    {
        if (solution is null)
        {
            throw new ArgumentNullException(nameof(solution));
        }

        var found = new List<StartPoint>();
        foreach (var project in solution.Projects.Where(p => p.Language == LanguageNames.CSharp))
        {
            var compilation = await project.GetCompilationAsync(cancellationToken).ConfigureAwait(false);
            if (compilation is null)
            {
                continue;
            }

            found.AddRange(MethodLocator.SourceMethods(compilation.Assembly.GlobalNamespace)
                .Select(method => new StartPoint(method, ControllerEndpointDetector.Detect(method))));

            foreach (var tree in compilation.SyntaxTrees)
            {
                var root = await tree.GetRootAsync(cancellationToken).ConfigureAwait(false);
                var model = compilation.GetSemanticModel(tree);
                found.AddRange(root.DescendantNodes()
                    .OfType<InvocationExpressionSyntax>()
                    .Select(invocation => MinimalApiDetector.Detect(model, invocation, cancellationToken))
                    .OfType<StartPoint>());
            }
        }

        // A project with several target frameworks declares each endpoint once per framework.
        return found
            .SelectMany(start => start.Endpoints.Select(endpoint => (
                Start: start with { Endpoints = ImmutableArray.Create(endpoint) },
                Endpoint: endpoint,
                Location: SymbolClassifier.Declaration(SymbolClassifier.Definition(start.Method)))))
            .GroupBy(e => (e.Endpoint, e.Location))
            .Select(g => g.First())
            .OrderBy(e => e.Endpoint.RouteTemplate, StringComparer.Ordinal)
            .ThenBy(e => e.Endpoint.HttpMethod, StringComparer.Ordinal)
            .ThenBy(e => e.Location?.FilePath, StringComparer.Ordinal)
            .ThenBy(e => e.Location?.Line)
            .ThenBy(e => e.Location?.Column)
            .Select(e => e.Start)
            .ToImmutableArray();
    }

    private static bool Matches(EndpointInfo endpoint, string httpMethod, string route) =>
        RouteText.AreSame(endpoint.RouteTemplate, route)
        && (endpoint.HttpMethod == RouteText.AnyMethod
            || string.Equals(endpoint.HttpMethod, httpMethod, StringComparison.OrdinalIgnoreCase));

    private static string Describe(IEnumerable<StartPoint> endpoints) =>
        string.Join("\n", endpoints.Select(e =>
            $"  {e.Endpoints[0].HttpMethod} {e.Endpoints[0].RouteTemplate}  ({SymbolNames.FullName(e.Method)})"));
}
