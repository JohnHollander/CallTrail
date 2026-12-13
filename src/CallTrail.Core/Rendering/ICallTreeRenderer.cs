using CallTrail.Core.Model;

namespace CallTrail.Core.Rendering;

/// <summary>
/// Turns a <see cref="CallTree"/> into text. Renderers only read the model; they never analyze code.
/// </summary>
public interface ICallTreeRenderer
{
    /// <summary>Renders the tree. Lines end with <c>\n</c> on every platform, so output is deterministic.</summary>
    /// <param name="tree">The tree to render.</param>
    /// <returns>The rendered text.</returns>
    string Render(CallTree tree);
}
