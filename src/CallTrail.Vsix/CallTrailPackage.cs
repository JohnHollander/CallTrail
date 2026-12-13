using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using CallTrail.Vsix.Services;
using CallTrail.Vsix.ToolWindows;
using Community.VisualStudio.Toolkit;
using Microsoft.VisualStudio.Shell;

namespace CallTrail.Vsix;

/// <summary>
/// The CallTrail package: registers the Show Call Tree command and the Call Tree tool window.
/// Loads in the background; nothing runs until the command is used.
/// </summary>
[PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
[InstalledProductRegistration(Vsix.Name, Vsix.Description, Vsix.Version)]
[ProvideMenuResource("Menus.ctmenu", 1)]
[ProvideToolWindow(typeof(CallTreeToolWindow.Pane), Style = VsDockStyle.Tabbed, Window = WindowGuids.SolutionExplorer)]
[Guid(PackageGuids.CallTrailString)]
public sealed class CallTrailPackage : ToolkitPackage
{
    /// <summary>Writes errors to the "CallTrail" output pane.</summary>
    internal OutputPaneLogger Logger { get; } = new();

    /// <inheritdoc />
    protected override async Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
    {
        await JoinableTaskFactory.SwitchToMainThreadAsync(cancellationToken);
        await this.RegisterCommandsAsync();
        this.RegisterToolWindows();
    }
}
