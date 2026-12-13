using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.MSBuild;

namespace CallTrail.Cli;

/// <summary>Opens a solution or project with MSBuild, the way the tests do.</summary>
internal static class WorkspaceLoader
{
    /// <summary>
    /// Loads the solution or project at <paramref name="path"/>. Problems loading individual projects
    /// are written to <paramref name="log"/>: the tree may then miss calls into those projects.
    /// </summary>
    public static async Task<(MSBuildWorkspace Workspace, Solution Solution)> LoadAsync(
        string path,
        TextWriter log,
        CancellationToken cancellationToken)
    {
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"No solution or project at '{fullPath}'.", fullPath);
        }

        var workspace = MSBuildWorkspace.Create();
        try
        {
            var solution = IsProject(fullPath)
                ? (await workspace.OpenProjectAsync(fullPath, cancellationToken: cancellationToken)).Solution
                : await workspace.OpenSolutionAsync(fullPath, cancellationToken: cancellationToken);

            foreach (var diagnostic in workspace.Diagnostics)
            {
                log.WriteLine($"{diagnostic.Kind}: {diagnostic.Message}");
            }

            return (workspace, solution);
        }
        catch
        {
            workspace.Dispose();
            throw;
        }
    }

    private static bool IsProject(string path) =>
        path.EndsWith(".csproj", StringComparison.OrdinalIgnoreCase);
}
