using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Finds the method that contains a position in a document, such as the caret in an editor.
/// </summary>
public static class EnclosingMethodFinder
{
    /// <summary>
    /// Finds the innermost method, constructor, operator, accessor or local function whose declaration
    /// contains <paramref name="position"/>. A position inside a lambda gives the method that declares the lambda,
    /// because the lambda's calls belong to that method in the call tree.
    /// </summary>
    /// <param name="document">The document, including any unsaved changes.</param>
    /// <param name="position">0-based character offset in the document's text.</param>
    /// <param name="cancellationToken">Cancels the search.</param>
    /// <returns>
    /// The method, or <see langword="null"/> when the position is not inside one
    /// (for example on a field) or the document is not C#.
    /// </returns>
    public static async Task<IMethodSymbol?> FindAsync(Document document, int position, CancellationToken cancellationToken = default)
    {
        if (document is null)
        {
            throw new ArgumentNullException(nameof(document));
        }

        var root = await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var semanticModel = await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false);
        if (root is null || semanticModel is null || root.Language != LanguageNames.CSharp)
        {
            return null;
        }

        var clamped = Math.Max(0, Math.Min(position, root.FullSpan.End));
        var token = root.FindToken(clamped);
        foreach (var node in token.Parent?.AncestorsAndSelf() ?? Enumerable.Empty<SyntaxNode>())
        {
            if (node is BaseTypeDeclarationSyntax)
            {
                return null;
            }

            if (DeclaredMethod(semanticModel, node, cancellationToken) is { } method)
            {
                return method;
            }
        }

        return null;
    }

    private static IMethodSymbol? DeclaredMethod(SemanticModel semanticModel, SyntaxNode node, CancellationToken cancellationToken) =>
        node switch
        {
            BaseMethodDeclarationSyntax or AccessorDeclarationSyntax or LocalFunctionStatementSyntax =>
                semanticModel.GetDeclaredSymbol(node, cancellationToken) as IMethodSymbol,

            // An expression-bodied property or indexer (int X => ...) has no accessor syntax: it is the getter.
            BasePropertyDeclarationSyntax property when ExpressionBody(property) is not null =>
                (semanticModel.GetDeclaredSymbol(node, cancellationToken) as IPropertySymbol)?.GetMethod,

            _ => null,
        };

    private static ArrowExpressionClauseSyntax? ExpressionBody(BasePropertyDeclarationSyntax property) => property switch
    {
        PropertyDeclarationSyntax p => p.ExpressionBody,
        IndexerDeclarationSyntax i => i.ExpressionBody,
        _ => null,
    };
}
