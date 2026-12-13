using System;
using System.Threading.Tasks;
using CallTrail.Core.Model;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Text;
using Microsoft.VisualStudio.Text.Editor;

namespace CallTrail.Vsix.Services;

/// <summary>Opens a source location in the editor and puts the caret there.</summary>
internal static class NavigationService
{
    /// <summary>
    /// Opens <paramref name="location"/>'s file and moves the caret to its line and column.
    /// Positions past the end of a line or file (after an edit) are clamped.
    /// </summary>
    /// <exception cref="InvalidOperationException">The file could not be opened in a text editor.</exception>
    public static async Task GoToAsync(SourceLocation location)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

        var documentView = await VS.Documents.OpenAsync(location.FilePath);
        var textView = documentView?.TextView
            ?? throw new InvalidOperationException($"Could not open '{location.FilePath}' in a text editor.");

        var snapshot = textView.TextSnapshot;
        var lineNumber = Clamp(location.Line - 1, 0, snapshot.LineCount - 1);
        var line = snapshot.GetLineFromLineNumber(lineNumber);
        var point = new SnapshotPoint(snapshot, line.Start.Position + Clamp(location.Column - 1, 0, line.Length));

        textView.Caret.MoveTo(point);
        textView.ViewScroller.EnsureSpanVisible(new SnapshotSpan(point, 0), EnsureSpanVisibleOptions.AlwaysCenter);
        textView.VisualElement.Focus();
    }

    private static int Clamp(int value, int min, int max) => Math.Max(min, Math.Min(value, max));
}
