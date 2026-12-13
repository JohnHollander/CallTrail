using System;

namespace CallTrail.Core.Model;

/// <summary>
/// Facts about a node that explain why it has no (or limited) children.
/// </summary>
[Flags]
public enum NodeFlags
{
    /// <summary>Nothing special.</summary>
    None = 0,

    /// <summary>The method already appears higher up on the same path. It is not expanded again.</summary>
    Recursive = 1 << 0,

    /// <summary>The maximum depth was reached. The method may call more than is shown.</summary>
    DepthLimitReached = 1 << 1,

    /// <summary>The method is outside the solution (framework or NuGet). It is never expanded.</summary>
    External = 1 << 2,
}
