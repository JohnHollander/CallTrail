using System;
using System.Collections.Generic;
using System.Linq;
using CallTrail.Core.Rendering;
using Microsoft.VisualStudio.Imaging.Interop;

namespace CallTrail.Vsix.ViewModels;

/// <summary>
/// One row in the tool window's tree. Wraps an <see cref="OutlineRow"/> from Core; child rows are created
/// only when the tree view asks for them, so large trees stay cheap.
/// </summary>
internal sealed class CallNodeViewModel : ObservableObject
{
    /// <summary>Rows above this depth start expanded.</summary>
    private const int InitiallyExpandedLevels = 3;

    private readonly int _depth;
    private IReadOnlyList<CallNodeViewModel>? _children;
    private bool _isExpanded;

    public CallNodeViewModel(OutlineRow row, int depth)
    {
        Row = row;
        _depth = depth;
        _isExpanded = depth < InitiallyExpandedLevels;
    }

    /// <summary>The row from Core.</summary>
    public OutlineRow Row { get; }

    /// <summary>The text shown in the tree.</summary>
    public string Label => Row.Label;

    /// <summary>The icon for the kind of call or the method's flags.</summary>
    public ImageMoniker Icon => RowIcons.For(Row);

    /// <summary>
    /// What the row's markers mean, and where double-click or Enter goes as <c>path(line,column)</c>.
    /// </summary>
    public string? ToolTip
    {
        get
        {
            var target = Row.NavigationTarget is { } location
                ? $"{location.FilePath}({location.Line},{location.Column})"
                : null;
            var lines = new[] { Row.Explanation, target }.Where(line => line is not null).ToList();
            return lines.Count == 0 ? null : string.Join(Environment.NewLine, lines);
        }
    }

    /// <summary>The rows below this one.</summary>
    public IReadOnlyList<CallNodeViewModel> Children =>
        _children ??= Row.Children.Select(child => new CallNodeViewModel(child, _depth + 1)).ToList();

    /// <summary>Whether the row is expanded in the tree view.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        set => SetProperty(ref _isExpanded, value);
    }
}
