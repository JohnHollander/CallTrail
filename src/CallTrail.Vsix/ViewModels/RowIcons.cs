using CallTrail.Core.Model;
using CallTrail.Core.Rendering;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Imaging.Interop;

namespace CallTrail.Vsix.ViewModels;

/// <summary>Picks a Visual Studio icon for a row in the tree.</summary>
internal static class RowIcons
{
    public static ImageMoniker For(OutlineRow row) => row.Kind switch
    {
        OutlineRowKind.Method => ForMethod(row.Flags),
        OutlineRowKind.Dispatch => ForCall(row.CallKind),
        _ => KnownMonikers.StatusInformation,
    };

    private static ImageMoniker ForMethod(NodeFlags flags)
    {
        if (flags.HasFlag(NodeFlags.Recursive))
        {
            return KnownMonikers.Recursion;
        }

        if (flags.HasFlag(NodeFlags.DepthLimitReached))
        {
            return KnownMonikers.Ellipsis;
        }

        return flags.HasFlag(NodeFlags.External) ? KnownMonikers.Reference : KnownMonikers.MethodPublic;
    }

    private static ImageMoniker ForCall(CallKind? kind) => kind switch
    {
        CallKind.Interface => KnownMonikers.InterfacePublic,
        CallKind.Virtual => KnownMonikers.Overridden,
        CallKind.Delegate => KnownMonikers.DelegatePublic,

        // A direct call only gets its own row when the compiler could not resolve it.
        _ => KnownMonikers.QuestionMark,
    };
}
