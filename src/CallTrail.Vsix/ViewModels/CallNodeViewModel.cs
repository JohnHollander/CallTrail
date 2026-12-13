using System.Collections.Generic;
using System.Linq;
using CallTrail.Core.Rendering;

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

    /// <summary>Where double-click or Enter goes, as <c>path(line,column)</c>.</summary>
    public string? ToolTip => Row.NavigationTarget is { } target
        ? $"{target.FilePath}({target.Line},{target.Column})"
        : null;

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
