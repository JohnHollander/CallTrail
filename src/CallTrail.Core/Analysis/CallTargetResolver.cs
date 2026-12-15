using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CallTrail.Core.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.FindSymbols;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Finds the methods a call may run. Results are cached, so create one resolver per tree build:
/// a resolver must not outlive the <see cref="Solution"/> it reads.
/// </summary>
/// <remarks>
/// Interface calls: every implementation in the solution, with the overrides of those implementations.
/// Virtual calls: the member the receiver's type has, and every override in types derived from the receiver's type.
/// Abstract members are left out since they have no code to run. Implementations and overrides outside the
/// solution are only listed when the called member itself is declared in the solution.
/// </remarks>
internal sealed class CallTargetResolver
{
    private readonly Solution _solution;
    private readonly Dictionary<string, ImmutableArray<IMethodSymbol>> _implementations = new(StringComparer.Ordinal);
    private readonly Dictionary<string, ImmutableArray<IMethodSymbol>> _overrides = new(StringComparer.Ordinal);

    public CallTargetResolver(Solution solution)
    {
        _solution = solution;
    }

    /// <summary>
    /// The methods <paramref name="call"/> may run, sorted by name. Empty when none are known, which is always
    /// the case for delegates and unresolved calls.
    /// </summary>
    public async Task<ImmutableArray<IMethodSymbol>> ResolveAsync(CallSite call, CancellationToken cancellationToken)
    {
        if (call.Target is not { } target)
        {
            return ImmutableArray<IMethodSymbol>.Empty;
        }

        switch (call.Kind)
        {
            case CallKind.Direct:
                return ImmutableArray.Create(target);
            case CallKind.Delegate:
                return ImmutableArray<IMethodSymbol>.Empty;
            case CallKind.Interface:
                return Clean(target, await InterfaceTargetsAsync(target, cancellationToken).ConfigureAwait(false));
            case CallKind.Virtual:
                return Clean(target, await VirtualTargetsAsync(target, call.ReceiverType, cancellationToken).ConfigureAwait(false));
            default:
                throw new ArgumentOutOfRangeException(nameof(call), call.Kind, "Unknown call kind.");
        }
    }

    private async Task<List<IMethodSymbol>> InterfaceTargetsAsync(IMethodSymbol target, CancellationToken cancellationToken)
    {
        // The interface member itself is a target when it has a default implementation.
        var targets = new List<IMethodSymbol> { target };
        var implementations = await ImplementationsAsync(target, cancellationToken).ConfigureAwait(false);
        foreach (var implementation in implementations)
        {
            targets.Add(implementation);
            if (IsOverridable(implementation))
            {
                targets.AddRange(await OverridesAsync(implementation, cancellationToken).ConfigureAwait(false));
            }
        }

        return targets
            .Where(t => TypeCompatibility.MayImplement(t.ContainingType, target.ContainingType))
            .ToList();
    }

    private async Task<List<IMethodSymbol>> VirtualTargetsAsync(
        IMethodSymbol target,
        INamedTypeSymbol? receiverType,
        CancellationToken cancellationToken)
    {
        // Not a class (an interface or a type parameter): all that is known is that it has the member.
        var receiver = receiverType is { TypeKind: not TypeKind.Interface } ? receiverType : target.ContainingType;

        var overrides = await OverridesAsync(target, cancellationToken).ConfigureAwait(false);
        var targets = overrides
            .Where(o => TypeCompatibility.MayDeriveFrom(o.ContainingType, receiver))
            .ToList();
        targets.Add(InheritedMember(target, receiver));
        return targets;
    }

    /// <summary>
    /// What an object of exactly type <paramref name="receiver"/> runs: the closest override of
    /// <paramref name="target"/> in the type or its base types.
    /// </summary>
    private static IMethodSymbol InheritedMember(IMethodSymbol target, INamedTypeSymbol receiver)
    {
        var targetKey = SymbolClassifier.Key(target.OriginalDefinition);
        return TypeCompatibility.SelfAndBaseTypes(receiver)
            .SelectMany(type => type.GetMembers(target.Name).OfType<IMethodSymbol>())
            .FirstOrDefault(member => IsOrOverrides(member, targetKey)) ?? target;
    }

    private static bool IsOrOverrides(IMethodSymbol method, string targetKey)
    {
        for (var current = method; current is not null; current = current.OverriddenMethod)
        {
            if (SymbolClassifier.Key(current.OriginalDefinition) == targetKey)
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsOverridable(IMethodSymbol method) =>
        method.ContainingType.TypeKind == TypeKind.Class
        && (method.IsVirtual || method.IsAbstract || method.IsOverride)
        && !method.IsSealed;

    private Task<ImmutableArray<IMethodSymbol>> ImplementationsAsync(IMethodSymbol target, CancellationToken cancellationToken) =>
        FindAsync(
            _implementations,
            target,
            symbol => SymbolFinder.FindImplementationsAsync(symbol, _solution, cancellationToken: cancellationToken));

    private Task<ImmutableArray<IMethodSymbol>> OverridesAsync(IMethodSymbol target, CancellationToken cancellationToken) =>
        FindAsync(
            _overrides,
            target,
            symbol => SymbolFinder.FindOverridesAsync(symbol, _solution, cancellationToken: cancellationToken));

    private static async Task<ImmutableArray<IMethodSymbol>> FindAsync(
        Dictionary<string, ImmutableArray<IMethodSymbol>> cache,
        IMethodSymbol target,
        Func<ISymbol, Task<IEnumerable<ISymbol>>> search)
    {
        var definition = target.OriginalDefinition;
        var key = SymbolClassifier.Key(definition);
        if (cache.TryGetValue(key, out var cached))
        {
            return cached;
        }

        // Roslyn searches for properties, not for their accessors.
        var found = await search(definition.AssociatedSymbol ?? definition).ConfigureAwait(false);
        var includeExternal = SymbolClassifier.IsInSource(definition);
        var methods = found
            .Select(symbol => MatchingMethod(symbol, definition.MethodKind))
            .OfType<IMethodSymbol>()
            .Where(m => !m.IsImplicitlyDeclared && (includeExternal || SymbolClassifier.IsInSource(m)))
            .ToImmutableArray();
        cache[key] = methods;
        return methods;
    }

    private static IMethodSymbol? MatchingMethod(ISymbol symbol, MethodKind kind) => symbol switch
    {
        IMethodSymbol method => method,
        IPropertySymbol property => kind == MethodKind.PropertySet ? property.SetMethod : property.GetMethod,
        _ => null,
    };

    /// <summary>
    /// Removes abstract members and duplicates (a project with several target frameworks declares each method
    /// once per framework) and sorts, so the same input always gives the same tree.
    /// </summary>
    private static ImmutableArray<IMethodSymbol> Clean(IMethodSymbol target, List<IMethodSymbol> targets)
    {
        var targetKey = SymbolClassifier.Key(SymbolClassifier.Definition(target));
        return targets
            .Where(t => !t.IsAbstract)
            .Select(t => (Method: t, Key: SymbolClassifier.Key(SymbolClassifier.Definition(t))))
            .GroupBy(t => t.Key, StringComparer.Ordinal)
            // Keep the called member as it was called, with its type arguments.
            .Select(g => (Method: g.Key == targetKey ? target : g.First().Method, g.Key))
            .OrderBy(t => SymbolNames.FullName(t.Method), StringComparer.Ordinal)
            .ThenBy(t => t.Key, StringComparer.Ordinal)
            .Select(t => t.Method)
            .ToImmutableArray();
    }
}
