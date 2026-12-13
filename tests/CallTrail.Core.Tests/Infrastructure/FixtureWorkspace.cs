using System.Runtime.CompilerServices;
using CallTrail.Core.Analysis;
using CallTrail.Core.Model;
using Microsoft.Build.Locator;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace CallTrail.Core.Tests.Infrastructure;

/// <summary>
/// Loads <c>tests/Fixtures/Fixtures.sln</c> once per test class (use as an xUnit class fixture).
/// Fails if any project cannot be loaded, so a broken fixture never passes as an empty tree.
/// </summary>
public sealed class FixtureWorkspace : IAsyncLifetime
{
    private static readonly object _registrationLock = new();
    private MSBuildWorkspace? _workspace;

    public Solution Solution => _workspace?.CurrentSolution
        ?? throw new InvalidOperationException("The fixture solution has not been loaded.");

    public static string FixturesDirectory([CallerFilePath] string callerFilePath = "") =>
        Path.GetFullPath(Path.Combine(Path.GetDirectoryName(callerFilePath)!, "..", "..", "Fixtures"));

    public async Task InitializeAsync()
    {
        RegisterMSBuild();
        _workspace = MSBuildWorkspace.Create();
        await _workspace.OpenSolutionAsync(Path.Combine(FixturesDirectory(), "Fixtures.sln"));

        var failures = _workspace.Diagnostics
            .Where(d => d.Kind == WorkspaceDiagnosticKind.Failure)
            .Select(d => d.Message)
            .ToList();
        if (failures.Count > 0)
        {
            throw new InvalidOperationException("Loading the fixtures failed:\n" + string.Join("\n", failures));
        }
    }

    public Task DisposeAsync()
    {
        _workspace?.Dispose();
        return Task.CompletedTask;
    }

    public async Task<CallTree> BuildAsync(string methodName, CallTreeOptions? options = null)
    {
        var method = await MethodLocator.FindAsync(Solution, methodName);
        return await CallTreeBuilder.BuildAsync(Solution, method, options ?? CallTreeOptions.Default);
    }

    /// <summary>MSBuild can be registered only once per process, and test classes may run in parallel.</summary>
    private static void RegisterMSBuild()
    {
        lock (_registrationLock)
        {
            if (!MSBuildLocator.IsRegistered)
            {
                MSBuildLocator.RegisterDefaults();
            }
        }
    }
}
