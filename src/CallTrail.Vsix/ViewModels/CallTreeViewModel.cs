using System;
using System.Collections.ObjectModel;
using System.Threading;
using System.Threading.Tasks;
using CallTrail.Core.Model;
using CallTrail.Core.Rendering;
using CallTrail.Vsix.Services;

namespace CallTrail.Vsix.ViewModels;

/// <summary>
/// State of the Call Tree tool window: the status line and the tree. Only used on the UI thread.
/// </summary>
internal sealed class CallTreeViewModel : ObservableObject
{
    private readonly OutputPaneLogger _logger;
    private CancellationTokenSource? _currentRun;
    private string _status = "Right-click a method in a C# file and choose Show Call Tree.";
    private bool _isBusy;

    public CallTreeViewModel(OutputPaneLogger logger)
    {
        _logger = logger;
    }

    /// <summary>The root row (zero or one item; a collection so the tree view can bind to it).</summary>
    public ObservableCollection<CallNodeViewModel> Rows { get; } = new();

    /// <summary>What the window is doing, or what went wrong.</summary>
    public string Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    /// <summary>Whether an analysis is running.</summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set => SetProperty(ref _isBusy, value);
    }

    /// <summary>
    /// Starts a new analysis: cancels the one still running, clears the tree and shows <paramref name="status"/>.
    /// </summary>
    /// <returns>The token for the new analysis. It is cancelled when another analysis starts.</returns>
    public CancellationToken BeginRun(string status)
    {
        // The previous run only reads its token; it is not disposed here because that run may still be using it.
        _currentRun?.Cancel();
        _currentRun = new CancellationTokenSource();
        Rows.Clear();
        Status = status;
        IsBusy = true;
        return _currentRun.Token;
    }

    /// <summary>Shows a finished tree.</summary>
    public void ShowTree(CallTree tree)
    {
        Rows.Clear();
        Rows.Add(new CallNodeViewModel(CallTreeOutline.Build(tree), depth: 0));
        Status = $"Call tree of {tree.Root.FullName}. Double-click a row or press Enter to go to the code.";
        IsBusy = false;
    }

    /// <summary>Clears the tree and shows a message instead.</summary>
    public void ShowMessage(string message)
    {
        Rows.Clear();
        Status = message;
        IsBusy = false;
    }

    /// <summary>
    /// Shows an error in the window (short) and in the CallTrail output pane (with the full exception).
    /// </summary>
    public async Task ReportErrorAsync(string what, Exception exception)
    {
        Status = $"{what}: {exception.Message} See the CallTrail output pane for details.";
        IsBusy = false;
        await _logger.WriteLineAsync($"{what}{Environment.NewLine}{exception}");
    }

    /// <summary>Goes to the code for <paramref name="row"/>. Errors are reported, not thrown.</summary>
    public async Task OpenAsync(CallNodeViewModel row)
    {
        if (row.Row.NavigationTarget is not { } target)
        {
            return;
        }

        try
        {
            await NavigationService.GoToAsync(target);
        }
        catch (Exception exception)
        {
            await ReportErrorAsync($"Could not open {target.FilePath}", exception);
        }
    }
}
