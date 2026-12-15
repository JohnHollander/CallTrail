using System;
using System.Collections.Immutable;
using System.Linq;
using CallTrail.Core.Model;

namespace CallTrail.Core.Rendering;

/// <summary>What a row in a call tree outline stands for.</summary>
public enum OutlineRowKind
{
    /// <summary>A method (the root, or the target of a call).</summary>
    Method,

    /// <summary>
    /// An interface, virtual or delegate call, or a call that could not be resolved.
    /// Its children are the methods that may run.
    /// </summary>
    Dispatch,

    /// <summary>An explanation under a call that has no known target.</summary>
    NoTarget,
}

/// <summary>
/// One row of a call tree outline, ready to be shown in a tree view.
/// </summary>
/// <param name="Kind">What the row stands for.</param>
/// <param name="Label">The text to show, worded the same way as <see cref="TextRenderer"/>.</param>
/// <param name="Flags">The node's flags, for icons. <see cref="NodeFlags.None"/> for rows that are not methods.</param>
/// <param name="Declaration">Where the method is declared, if the row is a method in source.</param>
/// <param name="CallSite">Where the call is made. <see langword="null"/> for the root.</param>
/// <param name="Children">The rows below this one.</param>
/// <param name="CallKind">
/// How the call is dispatched, for icons. <see langword="null"/> for the root and for rows that are not a call
/// themselves: the candidates and explanations below a <see cref="OutlineRowKind.Dispatch"/> row.
/// </param>
/// <param name="Explanation">
/// What the row's markers mean, in full sentences for a tooltip. <see langword="null"/> when there is nothing to explain.
/// </param>
public sealed record OutlineRow(
    OutlineRowKind Kind,
    string Label,
    NodeFlags Flags,
    SourceLocation? Declaration,
    SourceLocation? CallSite,
    ImmutableArray<OutlineRow> Children,
    CallKind? CallKind = null,
    string? Explanation = null)
{
    /// <summary>The rows below this one. Never a default array.</summary>
    public ImmutableArray<OutlineRow> Children { get; init; } =
        Children.IsDefault ? ImmutableArray<OutlineRow>.Empty : Children;

    /// <summary>
    /// Where to go when the row is opened: the declaration when it is in source, otherwise the call site
    /// (for external methods and calls without a known target).
    /// </summary>
    public SourceLocation? NavigationTarget => Declaration ?? CallSite;
}

/// <summary>
/// Turns a <see cref="CallTree"/> into rows for a tree view, with the same structure as <see cref="TextRenderer"/>:
/// a direct call is shown as its target; any other call gets its own row with the candidates below it.
/// </summary>
public static class CallTreeOutline
{
    /// <summary>Builds the outline of <paramref name="tree"/>. The returned row is the root method.</summary>
    public static OutlineRow Build(CallTree tree)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }

        var root = MethodRow(tree.Root, callSite: null);
        return tree.Endpoint is { } endpoint
            ? root with { Label = root.Label + "  [" + RenderText.Endpoint(endpoint) + "]" }
            : root;
    }

    private static ImmutableArray<OutlineRow> EdgeRows(ImmutableArray<CallEdge> edges) =>
        edges.Select(EdgeRow).ToImmutableArray();

    private static OutlineRow EdgeRow(CallEdge edge)
    {
        if (RenderText.IsPlainCall(edge))
        {
            return MethodRow(edge.Targets[0], edge.CallSite) with { CallKind = edge.Kind };
        }

        var children = edge.Targets.IsEmpty
            ? ImmutableArray.Create(new OutlineRow(
                OutlineRowKind.NoTarget,
                "(" + RenderText.NoTargets(edge.Kind) + ")",
                NodeFlags.None,
                Declaration: null,
                edge.CallSite,
                ImmutableArray<OutlineRow>.Empty))
            : edge.Targets.Select(target => MethodRow(target, edge.CallSite)).ToImmutableArray();

        return new OutlineRow(
            OutlineRowKind.Dispatch,
            "[" + RenderText.KindLabel(edge.Kind) + "] " + edge.CalledMember,
            NodeFlags.None,
            Declaration: null,
            edge.CallSite,
            children,
            edge.Kind,
            RenderText.ExplainCall(edge));
    }

    private static OutlineRow MethodRow(CallNode node, SourceLocation? callSite) => new(
        OutlineRowKind.Method,
        node.FullName + RenderText.FlagSuffix(node.Flags),
        node.Flags,
        node.Location,
        callSite,
        EdgeRows(node.Children),
        Explanation: RenderText.ExplainFlags(node.Flags));
}
