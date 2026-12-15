using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Compares types across compilations, to rule out call targets that cannot run.
/// When in doubt every method answers "possible", so a real target is never hidden.
/// </summary>
internal static class TypeCompatibility
{
    /// <summary>The type and its base types, most derived first.</summary>
    public static IEnumerable<INamedTypeSymbol> SelfAndBaseTypes(INamedTypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            yield return current;
        }
    }

    /// <summary>
    /// Whether an object of type <paramref name="type"/> (or derived from it) can be used as <paramref name="receiver"/>,
    /// a class. <c>Handler&lt;A&gt;</c> is not a <c>Handler&lt;B&gt;</c>, but <c>Handler&lt;T&gt;</c> may be.
    /// </summary>
    public static bool MayDeriveFrom(INamedTypeSymbol type, INamedTypeSymbol receiver) =>
        SelfAndBaseTypes(type).Any(t => MayBeSame(t, receiver));

    /// <summary>
    /// Whether a member of <paramref name="type"/> can run for a call through <paramref name="calledInterface"/>.
    /// Only a type that implements the same interface with other type arguments is ruled out. A type that does not
    /// implement the interface itself is possible: a derived type may implement it with the inherited member.
    /// </summary>
    public static bool MayImplement(INamedTypeSymbol type, INamedTypeSymbol calledInterface)
    {
        var sameInterface = type.AllInterfaces.Where(i => IsSameDefinition(i, calledInterface)).ToList();
        return sameInterface.Count == 0 || sameInterface.Any(i => MayBeSame(i, calledInterface));
    }

    /// <summary>
    /// Whether two types can be the same once their type parameters are known. Type arguments of variant
    /// type parameters (<c>in</c>, <c>out</c>) are not compared.
    /// </summary>
    private static bool MayBeSame(ITypeSymbol left, ITypeSymbol right)
    {
        // Type parameters, arrays, dynamic and so on: not worth ruling out.
        if (left is not INamedTypeSymbol leftType || right is not INamedTypeSymbol rightType)
        {
            return true;
        }

        // Tuples differ in element names but are the same type.
        leftType = leftType.TupleUnderlyingType ?? leftType;
        rightType = rightType.TupleUnderlyingType ?? rightType;
        if (!IsSameDefinition(leftType, rightType))
        {
            return false;
        }

        return !leftType.TypeParameters
            .Where((parameter, i) => parameter.Variance == VarianceKind.None
                && !MayBeSame(leftType.TypeArguments[i], rightType.TypeArguments[i]))
            .Any();
    }

    /// <summary>Symbols from different projects are different objects, so definitions are compared by documentation ID.</summary>
    private static bool IsSameDefinition(INamedTypeSymbol left, INamedTypeSymbol right) =>
        left.OriginalDefinition.GetDocumentationCommentId() == right.OriginalDefinition.GetDocumentationCommentId();
}
