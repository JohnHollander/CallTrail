using System;

namespace CallTrail.Core.Analysis;

/// <summary>
/// Thrown when a method name does not identify exactly one method in the solution's source.
/// The message says what was searched for and, for an ambiguous name, lists the candidates.
/// </summary>
public sealed class MethodLookupException : Exception
{
    /// <summary>Creates the exception with a message for the user.</summary>
    /// <param name="message">What went wrong and how to fix the name.</param>
    public MethodLookupException(string message)
        : base(message)
    {
    }
}
