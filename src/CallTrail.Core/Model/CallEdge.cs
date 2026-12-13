using System.Collections.Immutable;

namespace CallTrail.Core.Model;

/// <summary>
/// One call made from a method: what is called, how it is dispatched, and which methods may run.
/// </summary>
/// <param name="Kind">How the call is dispatched.</param>
/// <param name="CalledMember">
/// The member named at the call site, such as <c>IOrderRepository.Find(int)</c>.
/// For interface and virtual calls this differs from the methods that actually run.
/// </param>
/// <param name="CallSite">Where the call is made.</param>
/// <param name="Targets">
/// The methods that may run. A <see cref="CallKind.Direct"/> call has exactly one.
/// Interface and virtual calls list every candidate found in the solution, never a guess.
/// Empty when no target could be found, such as an interface without implementations
/// or a delegate whose target is not known statically.
/// </param>
public sealed record CallEdge(
    CallKind Kind,
    string CalledMember,
    SourceLocation CallSite,
    ImmutableArray<CallNode> Targets)
{
    /// <summary>The methods that may run. Never a default array.</summary>
    public ImmutableArray<CallNode> Targets { get; init; } =
        Targets.IsDefault ? ImmutableArray<CallNode>.Empty : Targets;
}
