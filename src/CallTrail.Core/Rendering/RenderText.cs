using System;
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

    public static string Endpoint(EndpointInfo endpoint) => endpoint.HttpMethod + " " + endpoint.RouteTemplate;

    /// <summary>
    /// A direct call to exactly one target is shown as the target itself.
    /// Anything else gets its own line naming the called member, with the candidates below it.
    /// </summary>
    public static bool IsPlainCall(CallEdge edge) => edge.Kind == CallKind.Direct && edge.Targets.Length == 1;
}
