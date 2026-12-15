using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Finds where a call tree should start for a position in a document, such as the caret in an editor.
/// </summary>
public static class StartPointFinder
{
    /// <summary>
    /// Finds the handler when <paramref name="position"/> is on a minimal API call such as
    /// <c>app.MapGet("/orders", handler)</c>, otherwise the method found by <see cref="EnclosingMethodFinder"/>.
    /// </summary>
    /// <param name="document">The document, including any unsaved changes.</param>
    /// <param name="position">0-based character offset in the document's text.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>The method and its endpoints, or <see langword="null"/> when the position is in neither.</returns>
    public static async Task<StartPoint?> FindAsync(
        Document document,
        int position,
        CancellationToken cancellationToken = default)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        if (await FindMinimalApiAsync(document, position, cancellationToken).ConfigureAwait(false) is { } endpoint)
        {
            return endpoint;
        }

        var method = await EnclosingMethodFinder.FindAsync(document, position, cancellationToken).ConfigureAwait(false);
        return method is null ? null : new StartPoint(method, ControllerEndpointDetector.Detect(method));
    }

    private static async Task<StartPoint?> FindMinimalApiAsync(
        Document document,
        int position,
        CancellationToken cancellationToken)
    {
        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var model = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || model is null || root.Language != LanguageNames.CSharp)
        {
            return null;
        }

        var token = root.FindToken(Math.Max(0, Math.Min(position, root.FullSpan.End)));
        return (token.Parent?.AncestorsAndSelf() ?? Enumerable.Empty<SyntaxNode>())
            .TakeWhile(node => node is not (MemberDeclarationSyntax or LocalFunctionStatementSyntax))
            .OfType<InvocationExpressionSyntax>()
            .SelectMany(ReceiverChain)
            .Select(invocation => MinimalApiDetector.Detect(model, invocation, cancellationToken))
            .FirstOrDefault(found => found is not null);
    }

    /// <summary>
    /// The call and the calls it is chained on, so that the position may be on <c>WithName</c> in
    /// <c>app.MapGet(...).WithName(...)</c>.
    /// </summary>
    private static IEnumerable<InvocationExpressionSyntax> ReceiverChain(InvocationExpressionSyntax invocation)
    {
        InvocationExpressionSyntax? current = invocation;
        while (current is not null)
        {
            yield return current;
            current = (current.Expression as MemberAccessExpressionSyntax)?.Expression as InvocationExpressionSyntax;
        }
    }
}
