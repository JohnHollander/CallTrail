namespace CallTrail.Core.Analysis;

/// <summary>
/// Settings for building a call tree.
/// </summary>
/// <param name="MaxDepth">
/// How many call levels below the root are shown. A method at this depth is not expanded;
/// it is marked <see cref="Model.NodeFlags.DepthLimitReached"/> when it makes calls. Must not be negative.
/// </param>
/// <param name="IncludeExternalCalls">
/// Whether calls into framework or NuGet assemblies are shown (as leaves). A call to a framework interface or
/// virtual member that has an implementation in the solution is always shown. Delegate invocations and
/// calls that could not be resolved are always shown, since they say something about the code itself.
/// </param>
public sealed record CallTreeOptions(int MaxDepth = 10, bool IncludeExternalCalls = true)
{
    /// <summary>The default settings: depth 10, external calls included.</summary>
    public static CallTreeOptions Default { get; } = new();
}
