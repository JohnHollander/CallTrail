using System.Collections.Immutable;
using CallTrail.Core.Model;

namespace CallTrail.Core.Tests.Infrastructure;

/// <summary>Short helpers for building call trees by hand in tests.</summary>
internal static class TreeBuilder
{
    public static CallNode Method(string type, string method, params CallEdge[] calls) =>
        Method(type, method, NodeFlags.None, calls);

    public static CallNode Method(string type, string method, NodeFlags flags, params CallEdge[] calls) =>
        new(
            new NodeId(type + "." + method),
            type,
            method,
            flags.HasFlag(NodeFlags.External) ? null : new SourceLocation($"C:/src/App/{type}.cs", 10, 5),
            flags,
            calls.ToImmutableArray());

    public static CallNode External(string type, string method) => Method(type, method, NodeFlags.External);

    public static CallEdge Call(CallNode target) =>
        new(CallKind.Direct, target.FullName, CallSite(), ImmutableArray.Create(target));

    public static CallEdge Dispatched(CallKind kind, string calledMember, params CallNode[] targets) =>
        new(kind, calledMember, CallSite(), targets.ToImmutableArray());

    public static CallTree Tree(CallNode root, params EndpointInfo[] endpoints) =>
        new(root, endpoints.ToImmutableArray());

    private static SourceLocation CallSite() => new("C:/src/App/Caller.cs", 20, 13);
}
