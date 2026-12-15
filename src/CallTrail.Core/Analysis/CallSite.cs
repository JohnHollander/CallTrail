using CallTrail.Core.Model;
using Microsoft.CodeAnalysis;

namespace CallTrail.Core.Analysis;

/// <summary>
/// One call found in a method body, before it is turned into a <see cref="CallEdge"/>.
/// </summary>
/// <param name="Kind">How the call is dispatched.</param>
/// <param name="Target">The member named at the call site, or <see langword="null"/> when it could not be resolved.</param>
/// <param name="CalledMember">Display text for the member named at the call site.</param>
/// <param name="Location">Where the call is made.</param>
/// <param name="ReceiverType">
/// The static type of the object the method is called on, or <see langword="null"/> when there is none
/// or it is not a named type (such as a type parameter).
/// </param>
internal sealed record CallSite(
    CallKind Kind,
    IMethodSymbol? Target,
    string CalledMember,
    SourceLocation Location,
    INamedTypeSymbol? ReceiverType = null);
