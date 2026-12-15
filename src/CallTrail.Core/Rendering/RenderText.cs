using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using CallTrail.Core.Model;

namespace CallTrail.Core.Rendering;

/// <summary>
/// Wording shared by the renderers, so every view describes the same facts the same way.
/// </summary>
internal static class RenderText
{
    public static string KindLabel(CallKind kind) => kind switch
    {
        CallKind.Direct => "call",
        CallKind.Interface => "interface",
        CallKind.Virtual => "virtual",
        CallKind.Delegate => "delegate",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown call kind."),
    };

    public static string NoTargets(CallKind kind) => kind switch
    {
        CallKind.Interface or CallKind.Virtual => "no implementations found in solution",
        CallKind.Delegate => "target not known statically",
        CallKind.Direct => "target could not be resolved",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown call kind."),
    };

    public static string FlagSuffix(NodeFlags flags)
    {
        var suffix = string.Empty;
        if (flags.HasFlag(NodeFlags.External))
        {
            suffix += " [external]";
        }

        if (flags.HasFlag(NodeFlags.Recursive))
        {
            suffix += " (recursive)";
        }

        if (flags.HasFlag(NodeFlags.DepthLimitReached))
        {
            suffix += " (depth limit reached)";
        }

        return suffix;
    }

    /// <summary>What an interface, virtual, delegate or unresolved call means, in full sentences.</summary>
    public static string ExplainCall(CallEdge edge) => (edge.Kind, edge.Targets.IsEmpty) switch
    {
        (CallKind.Interface, false) => "Interface call. Any of the implementations below may run.",
        (CallKind.Interface, true) => "Interface call. No implementation was found in the solution.",
        (CallKind.Virtual, false) => "Virtual call. Any of the methods below may run, depending on the object's type.",
        (CallKind.Virtual, true) => "Virtual call. No implementation was found in the solution.",
        (CallKind.Delegate, _) => "Delegate call. Which method runs is decided at run time.",
        (CallKind.Direct, _) => "The compiler could not tell which method is called "
            + "(a dynamic call, or code that does not compile).",
        _ => throw new ArgumentOutOfRangeException(nameof(edge), edge.Kind, "Unknown call kind."),
    };

    /// <summary>Why a method is not expanded, in full sentences, or <see langword="null"/> without flags.</summary>
    public static string? ExplainFlags(NodeFlags flags)
    {
        var sentences = new List<string>();
        if (flags.HasFlag(NodeFlags.External))
        {
            sentences.Add("Framework or NuGet method. Its code is not part of the solution.");
        }

        if (flags.HasFlag(NodeFlags.Recursive))
        {
            sentences.Add("Recursive: this method is already shown higher up on the same path.");
        }

        if (flags.HasFlag(NodeFlags.DepthLimitReached))
        {
            sentences.Add("Depth limit reached: this method makes calls that are not shown.");
        }

        return sentences.Count == 0 ? null : string.Join(" ", sentences);
    }

    /// <summary>All endpoints on one line, such as <c>GET /orders, HEAD /orders</c>.</summary>
    public static string Endpoints(ImmutableArray<EndpointInfo> endpoints) =>
        string.Join(", ", endpoints.Select(e => e.HttpMethod + " " + e.RouteTemplate));

    /// <summary>
    /// A direct call to exactly one target is shown as the target itself.
    /// Anything else gets its own line naming the called member, with the candidates below it.
    /// </summary>
    public static bool IsPlainCall(CallEdge edge) => edge.Kind == CallKind.Direct && edge.Targets.Length == 1;
}
