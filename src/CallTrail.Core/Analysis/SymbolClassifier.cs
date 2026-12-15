using System.Linq;
using CallTrail.Core.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Facts about method symbols: where they live, how they are identified and how a call to them is dispatched.
/// </summary>
internal static class SymbolClassifier
{
    /// <summary>
    /// The symbol whose body is analyzed and whose identity is used for the node: the generic definition,
    /// the static form of an extension method, and the implementing part of a partial method.
    /// </summary>
    public static IMethodSymbol Definition(IMethodSymbol method)
    {
        var definition = (method.ReducedFrom ?? method).OriginalDefinition;
        return definition.PartialImplementationPart ?? definition;
    }

    /// <summary>
    /// The symbol shown in the tree: as called (with type arguments), but an extension method in its static form.
    /// </summary>
    public static IMethodSymbol ForDisplay(IMethodSymbol method) => method.GetConstructedReducedFrom() ?? method;

    /// <summary>Whether the method is declared in the solution's source, as opposed to a referenced assembly.</summary>
    public static bool IsInSource(IMethodSymbol method) => method.Locations.Any(l => l.IsInSource);

    /// <summary>
    /// A stable identifier for a method definition, equal across compilations of the same solution.
    /// </summary>
    public static string Key(IMethodSymbol definition)
    {
        // Local functions and lambdas have no unique documentation ID: use their container and position.
        if (definition.MethodKind is not (MethodKind.LocalFunction or MethodKind.AnonymousFunction)
            && definition.GetDocumentationCommentId() is { } documentationId)
        {
            return documentationId;
        }

        var container = definition.ContainingSymbol is IMethodSymbol containingMethod
            ? Key(Definition(containingMethod))
            : definition.ContainingSymbol?.ToDisplayString() ?? string.Empty;
        var position = definition.Locations.FirstOrDefault()?.SourceSpan.Start ?? -1;
        return container + "#" + definition.Name + "@" + position;
    }

    /// <summary>
    /// How a call to <paramref name="target"/> through <paramref name="instance"/> is dispatched.
    /// </summary>
    /// <param name="target">The member named at the call site.</param>
    /// <param name="instance">The receiver of the call, or <see langword="null"/> for static calls.</param>
    public static CallKind DispatchKind(IMethodSymbol target, IOperation? instance)
    {
        if (target.MethodKind == MethodKind.DelegateInvoke)
        {
            return CallKind.Delegate;
        }

        // base.M() always runs exactly the base implementation.
        if (instance?.Syntax is BaseExpressionSyntax)
        {
            return CallKind.Direct;
        }

        if (!(target.IsVirtual || target.IsAbstract || target.IsOverride))
        {
            return CallKind.Direct;
        }

        if (target.ContainingType.TypeKind == TypeKind.Interface)
        {
            return CallKind.Interface;
        }

        // Nothing can override a sealed member, or any member of a sealed type or struct.
        if (target.IsSealed || target.ContainingType.IsSealed || target.IsStatic)
        {
            return CallKind.Direct;
        }

        return CallKind.Virtual;
    }

    /// <summary>Where the method is declared, or <see langword="null"/> when it is not in source.</summary>
    public static SourceLocation? Declaration(IMethodSymbol definition)
    {
        var location = definition.Locations.FirstOrDefault(l => l.IsInSource);
        return location is null ? null : ToSourceLocation(location);
    }

    /// <summary>Converts a Roslyn location to plain data with 1-based line and column.</summary>
    public static SourceLocation ToSourceLocation(Location location)
    {
        var span = location.GetLineSpan();
        return new SourceLocation(span.Path, span.StartLinePosition.Line + 1, span.StartLinePosition.Character + 1);
    }
}
