namespace CallTrail.Core.Model;

/// <summary>
/// How a call is dispatched, which says how certain its targets are.
/// </summary>
public enum CallKind
{
    /// <summary>A non-virtual call with exactly one known target.</summary>
    Direct,

    /// <summary>A call through an interface member. Targets are all implementations found in the solution.</summary>
    Interface,

    /// <summary>A call to a virtual or abstract member. Targets are the member and all overrides found in the solution.</summary>
    Virtual,

    /// <summary>A delegate invocation. The target usually cannot be known statically.</summary>
    Delegate,
}
