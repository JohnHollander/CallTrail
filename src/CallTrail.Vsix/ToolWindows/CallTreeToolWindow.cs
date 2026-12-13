using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using CallTrail.Vsix.ViewModels;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.Imaging;
using Microsoft.VisualStudio.Shell;

namespace CallTrail.Vsix.ToolWindows;

/// <summary>The Call Tree tool window. One instance; each Show Call Tree replaces its content.</summary>
internal sealed class CallTreeToolWindow : BaseToolWindow<CallTreeToolWindow>
{
    /// <inheritdoc />
    public override string GetTitle(int toolWindowId) => "Call Tree";

    /// <inheritdoc />
    public override Type PaneType => typeof(Pane);

    /// <inheritdoc />
    public override Task<FrameworkElement> CreateAsync(int toolWindowId, CancellationToken cancellationToken)
    {
        if (Package is not CallTrailPackage package)
        {
            throw new InvalidOperationException("The Call Tree window was created before the CallTrail package was loaded.");
        }

        return Task.FromResult<FrameworkElement>(new CallTreeControl(new CallTreeViewModel(package.Logger)));
    }

    /// <summary>The Visual Studio pane that hosts the control.</summary>
    [Guid("cf31736e-5847-46af-b3a5-7adb90ba1855")]
    internal sealed class Pane : ToolWindowPane
    {
        public Pane()
        {
            BitmapImageMoniker = KnownMonikers.CallHierarchy;
        }
    }
}
