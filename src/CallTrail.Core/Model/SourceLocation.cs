namespace CallTrail.Core.Model;

/// <summary>
/// A position in a source file. Plain data, so hosts can navigate without Roslyn types.
/// </summary>
/// <param name="FilePath">Absolute path of the source file.</param>
/// <param name="Line">1-based line number.</param>
/// <param name="Column">1-based column number.</param>
public sealed record SourceLocation(string FilePath, int Line, int Column);
