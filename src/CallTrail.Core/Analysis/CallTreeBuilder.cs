using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CallTrail.Core.Model;
using Microsoft.CodeAnalysis;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Builds the outgoing call tree of a method from the compiler's semantic model.
/// </summary>
public static class CallTreeBuilder
{
    /// <summary>
    /// Builds the call tree of <paramref name="method"/>, depth first.
    /// </summary>
    /// <param name="solution">The solution the method belongs to. Only its source is expanded.</param>
    /// <param name="method">The method the tree starts from.</param>
    /// <param name="options">Depth limit and which calls to include.</param>
    /// <param name="cancellationToken">Cancels the analysis.</param>
    /// <returns>
    /// The tree. Children are in call-site order. A method that already appears on the path above it is
    /// marked <see cref="NodeFlags.Recursive"/>, methods outside the solution <see cref="NodeFlags.External"/>,
    /// and methods at the depth limit <see cref="NodeFlags.DepthLimitReached"/>; none of these are expanded.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="CallTreeOptions.MaxDepth"/> is negative.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static async Task<CallTree> BuildAsync(
        Solution solution,
        IMethodSymbol method,
        CallTreeOptions options,
        CancellationToken cancellationToken = default)
    {
        if (solution is null)
        {
            throw new ArgumentNullException(nameof(solution));
        }

        if (method is null)
        {
            throw new ArgumentNullException(nameof(method));
        }

        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (options.MaxDepth < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.MaxDepth, "MaxDepth must not be negative.");
        }

        var session = new Session(new InvocationCollector(solution), options, cancellationToken);
        var root = await session.BuildNodeAsync(method, depth: 0, ImmutableHashSet<string>.Empty).ConfigureAwait(false);
        return new CallTree(root);
    }

    private sealed class Session
    {
        private readonly InvocationCollector _collector;
        private readonly CallTreeOptions _options;
        private readonly CancellationToken _cancellationToken;

        public Session(InvocationCollector collector, CallTreeOptions options, CancellationToken cancellationToken)
        {
            _collector = collector;
            _options = options;
            _cancellationToken = cancellationToken;
        }

        /// <param name="method">The method as called (it may be constructed or an extension in reduced form).</param>
        /// <param name="depth">Levels below the root.</param>
        /// <param name="path">Keys of the methods above this one, for cycle detection.</param>
        public async Task<CallNode> BuildNodeAsync(IMethodSymbol method, int depth, ImmutableHashSet<string> path)
        {
            _cancellationToken.ThrowIfCancellationRequested();

            var definition = SymbolClassifier.Definition(method);
            var key = SymbolClassifier.Key(definition);
            var display = SymbolClassifier.ForDisplay(method);

            CallNode Node(NodeFlags flags, ImmutableArray<CallEdge> children) => new(
                new NodeId(key),
                SymbolNames.TypeName(display),
                SymbolNames.MethodName(display),
                SymbolClassifier.Declaration(definition),
                flags,
                children);

            if (!SymbolClassifier.IsInSource(definition))
            {
                return Node(NodeFlags.External, ImmutableArray<CallEdge>.Empty);
            }

            if (path.Contains(key))
            {
                return Node(NodeFlags.Recursive, ImmutableArray<CallEdge>.Empty);
            }

            var calls = await RelevantCallsAsync(definition).ConfigureAwait(false);
            if (calls.IsEmpty)
            {
                return Node(NodeFlags.None, ImmutableArray<CallEdge>.Empty);
            }

            if (depth >= _options.MaxDepth)
            {
                return Node(NodeFlags.DepthLimitReached, ImmutableArray<CallEdge>.Empty);
            }

            var childPath = path.Add(key);
            var edges = ImmutableArray.CreateBuilder<CallEdge>(calls.Length);
            foreach (var call in calls)
            {
                edges.Add(await BuildEdgeAsync(call, depth + 1, childPath).ConfigureAwait(false));
            }

            return Node(NodeFlags.None, edges.MoveToImmutable());
        }

        private async Task<CallEdge> BuildEdgeAsync(CallSite call, int depth, ImmutableHashSet<string> path)
        {
            // A delegate's target is not known statically; an unresolved call has no target at all.
            if (call.Target is null || call.Kind == CallKind.Delegate)
            {
                return new CallEdge(call.Kind, call.CalledMember, call.Location, ImmutableArray<CallNode>.Empty);
            }

            var target = await BuildNodeAsync(call.Target, depth, path).ConfigureAwait(false);
            return new CallEdge(call.Kind, call.CalledMember, call.Location, ImmutableArray.Create(target));
        }

        private async Task<ImmutableArray<CallSite>> RelevantCallsAsync(IMethodSymbol definition)
        {
            var calls = await _collector.CollectAsync(definition, _cancellationToken).ConfigureAwait(false);
            if (_options.IncludeExternalCalls)
            {
                return calls;
            }

            return calls
                .Where(c => c.Target is null
                    || c.Kind == CallKind.Delegate
                    || SymbolClassifier.IsInSource(SymbolClassifier.Definition(c.Target)))
                .ToImmutableArray();
        }
    }
}
