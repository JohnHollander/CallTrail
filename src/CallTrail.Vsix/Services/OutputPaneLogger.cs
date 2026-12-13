using System;
using System.Threading.Tasks;
using Community.VisualStudio.Toolkit;

namespace CallTrail.Vsix.Services;

/// <summary>
/// Writes to the "CallTrail" pane of the Output window, so errors can be read and copied in full.
/// </summary>
internal sealed class OutputPaneLogger
{
    private OutputWindowPane? _pane;

    /// <summary>Writes one message, creating the pane the first time.</summary>
    public async Task WriteLineAsync(string message)
    {
        _pane ??= await VS.Windows.CreateOutputWindowPaneAsync("CallTrail");
        await _pane.WriteLineAsync($"[{DateTime.Now:HH:mm:ss}] {message}");
    }
}
