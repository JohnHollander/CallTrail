using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CallTrail.Vsix.ViewModels;
using Microsoft.VisualStudio.Shell;

namespace CallTrail.Vsix.ToolWindows;

/// <summary>The tool window's content: a status line and the call tree.</summary>
internal partial class CallTreeControl : UserControl
{
    public CallTreeControl(CallTreeViewModel viewModel)
    {
        ViewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    /// <summary>The window's state. The Show Call Tree command fills it.</summary>
    public CallTreeViewModel ViewModel { get; }

    private void OnTreeMouseDoubleClick(object sender, MouseButtonEventArgs e) => OpenSelectedRow(e);

    private void OnTreeKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            OpenSelectedRow(e);
        }
    }

    private void OpenSelectedRow(RoutedEventArgs e)
    {
        if (Tree.SelectedItem is not CallNodeViewModel row)
        {
            return;
        }

        e.Handled = true;

        // OpenAsync reports its own errors in the window and the output pane.
        ViewModel.OpenAsync(row).FireAndForget();
    }
}
