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
    /// <param name="method">The method the tree starts from. A controller action gets its endpoints on the root.</param>
    /// <param name="options">Depth limit and which calls to include.</param>
    /// <param name="cancellationToken">Cancels the analysis.</param>
    /// <returns>
    /// The tree. Children are in call-site order. Interface and virtual calls list every method in the solution
    /// that may run, sorted by name. A method that already appears on the path above it is
    /// marked <see cref="NodeFlags.Recursive"/>, methods outside the solution <see cref="NodeFlags.External"/>,
    /// and methods at the depth limit <see cref="NodeFlags.DepthLimitReached"/>; none of these are expanded.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="CallTreeOptions.MaxDepth"/> is negative.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static Task<CallTree> BuildAsync(
        Solution solution,
        IMethodSymbol method,
        CallTreeOptions options,
        CancellationToken cancellationToken = default)
    {
        if (method is null)
        {
            throw new ArgumentNullException(nameof(method));
        }

        var start = new StartPoint(method, ControllerEndpointDetector.Detect(method));
        return BuildAsync(solution, start, options, cancellationToken);
    }

    /// <summary>
    /// Builds the call tree of <paramref name="start"/>, depth first, with its endpoints on the root.
    /// See <see cref="BuildAsync(Solution, IMethodSymbol, CallTreeOptions, CancellationToken)"/>.
    /// </summary>
    /// <param name="solution">The solution the method belongs to. Only its source is expanded.</param>
    /// <param name="start">The method the tree starts from and the HTTP endpoints it handles.</param>
    /// <param name="options">Depth limit and which calls to include.</param>
    /// <param name="cancellationToken">Cancels the analysis.</param>
    /// <returns>The tree.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><see cref="CallTreeOptions.MaxDepth"/> is negative.</exception>
    /// <exception cref="OperationCanceledException"><paramref name="cancellationToken"/> was cancelled.</exception>
    public static async Task<CallTree> BuildAsync(
        Solution solution,
        StartPoint start,
        CallTreeOptions options,
        CancellationToken cancellationToken = default)
    {
        if (solution is null)
        {
            throw new ArgumentNullException(nameof(solution));
        }

        if (start is null)
        {
            throw new ArgumentNullException(nameof(start));
        }

        if (options is null)
        {
            throw new ArgumentNullException(nameof(options));
        }

        if (options.MaxDepth < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(options), options.MaxDepth, "MaxDepth must not be negative.");
        }

        var session = new Session(new InvocationCollector(solution), new CallTargetResolver(solution), options, cancellationToken);
        var root = await session.BuildNodeAsync(start.Method, depth: 0, ImmutableHashSet<string>.Empty).ConfigureAwait(false);
        return new CallTree(root, start.Endpoints);
    }

    private sealed class Session
    {
        private readonly InvocationCollector _collector;
        private readonly CallTargetResolver _resolver;
        private readonly CallTreeOptions _options;
        private readonly CancellationToken _cancellationToken;

        public Session(
            InvocationCollector collector,
            CallTargetResolver resolver,
            CallTreeOptions options,
            CancellationToken cancellationToken)
        {
            _collector = collector;
            _resolver = resolver;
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

        private async Task<CallEdge> BuildEdgeAsync(ResolvedCall call, int depth, ImmutableHashSet<string> path)
        {
            var targets = ImmutableArray.CreateBuilder<CallNode>(call.Targets.Length);
            foreach (var target in call.Targets)
            {
                targets.Add(await BuildNodeAsync(target, depth, path).ConfigureAwait(false));
            }

            return new CallEdge(call.Site.Kind, call.Site.CalledMember, call.Site.Location, targets.MoveToImmutable());
        }

        private async Task<ImmutableArray<ResolvedCall>> RelevantCallsAsync(IMethodSymbol definition)
        {
            var sites = await _collector.CollectAsync(definition, _cancellationToken).ConfigureAwait(false);
            var calls = ImmutableArray.CreateBuilder<ResolvedCall>(sites.Length);
            foreach (var site in sites)
            {
                _cancellationToken.ThrowIfCancellationRequested();
                var targets = await _resolver.ResolveAsync(site, _cancellationToken).ConfigureAwait(false);
                var call = new ResolvedCall(site, targets);
                if (IsRelevant(call))
                {
                    calls.Add(call);
                }
            }

            return calls.ToImmutable();
        }

        private bool IsRelevant(ResolvedCall call)
        {
            if (call.Site.Target is not { } called || call.Site.Kind == CallKind.Delegate)
            {
                return true;
            }

            // Like auto-properties, a property without code in any implementation is not worth a node.
            if (called.AssociatedSymbol is IPropertySymbol)
            {
                return call.Targets.Any(InvocationCollector.HasSourceBody);
            }

            return _options.IncludeExternalCalls
                || SymbolClassifier.IsInSource(SymbolClassifier.Definition(called))
                || call.Targets.Any(t => SymbolClassifier.IsInSource(SymbolClassifier.Definition(t)));
        }
    }

    /// <summary>A call with the methods it may run.</summary>
    private sealed record ResolvedCall(CallSite Site, ImmutableArray<IMethodSymbol> Targets);
}
