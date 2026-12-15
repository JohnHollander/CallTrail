using System;
using System.Threading;
using System.Threading.Tasks;
using CallTrail.Core.Analysis;
using CallTrail.Core.Model;
using CallTrail.Vsix.Services;
using CallTrail.Vsix.ToolWindows;
using CallTrail.Vsix.ViewModels;
using Community.VisualStudio.Toolkit;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.ComponentModelHost;
using Microsoft.VisualStudio.LanguageServices;
using Microsoft.VisualStudio.Shell;
using Microsoft.VisualStudio.Threading;
using Solution = Microsoft.CodeAnalysis.Solution;

namespace CallTrail.Vsix.Commands;

/// <summary>
/// Code editor context menu → Show Call Tree: builds the call tree of the method at the caret
/// and shows it in the Call Tree tool window.
/// </summary>
[Command(PackageGuids.CallTrailString, PackageIds.ShowCallTreeCommand)]
internal sealed class ShowCallTreeCommand : BaseCommand<ShowCallTreeCommand>
{
    /// <inheritdoc />
    protected override async Task ExecuteAsync(OleMenuCmdEventArgs e)
    {
        await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();

        var pane = await CallTreeToolWindow.ShowAsync();
        if (pane?.Content is not CallTreeControl control)
        {
            await ((CallTrailPackage)Package).Logger.WriteLineAsync("The Call Tree window could not be opened.");
            return;
        }

        var viewModel = control.ViewModel;
        var documentView = await VS.Documents.GetActiveDocumentViewAsync();
        if (documentView?.TextView is null || string.IsNullOrEmpty(documentView.FilePath))
        {
            viewModel.ShowMessage("Open a C# file and place the caret inside a method, then choose Show Call Tree.");
            return;
        }

        var filePath = documentView.FilePath!;
        var position = documentView.TextView.Caret.Position.BufferPosition.Position;
        var componentModel = await VS.Services.GetComponentModelAsync();
        var workspace = componentModel.GetService<VisualStudioWorkspace>();

        var cancellationToken = viewModel.BeginRun("Building call tree…");
        await RunAsync(viewModel, workspace.CurrentSolution, filePath, position, cancellationToken);
    }

    /// <summary>Analyzes on a background thread and shows the result, unless a newer run has started.</summary>
    private static async Task RunAsync(
        CallTreeViewModel viewModel,
        Solution solution,
        string filePath,
        int position,
        CancellationToken cancellationToken)
    {
        try
        {
            await TaskScheduler.Default;
            var tree = await BuildAsync(solution, filePath, position, cancellationToken);

            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
            if (tree is null)
            {
                viewModel.ShowMessage("Place the caret inside a C# method (or constructor, accessor or local function) or on a minimal API call such as app.MapGet, then choose Show Call Tree.");
            }
            else
            {
                viewModel.ShowTree(tree);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // A newer Show Call Tree replaced this run; the window already shows the newer one.
        }
        catch (Exception exception)
        {
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync();
            await viewModel.ReportErrorAsync("Building the call tree failed", exception);
        }
    }

    private static async Task<CallTree?> BuildAsync(
        Solution solution,
        string filePath,
        int position,
        CancellationToken cancellationToken)
    {
        var start = await SymbolAtCaretService.FindAsync(solution, filePath, position, cancellationToken);
        return start is null
            ? null
            : await CallTreeBuilder.BuildAsync(solution, start, CallTreeOptions.Default, cancellationToken);
    }
}
