using System.Runtime.CompilerServices;
using CallTrail.Cli;
using CallTrail.Core.Analysis;
using CallTrail.Core.Rendering;
using Microsoft.Build.Locator;

// MSBuild must be registered before any method that uses Roslyn's MSBuild workspace is compiled.
MSBuildLocator.RegisterDefaults();

var (arguments, error) = CliArguments.Parse(args);
if (arguments is null)
{
    Console.Error.WriteLine(error);
    Console.Error.WriteLine();
    Console.Error.WriteLine(CliArguments.Usage);
    return 2;
}

using var cancellation = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) =>
{
    e.Cancel = true;
    cancellation.Cancel();
};

try
{
    Console.Out.Write(await Cli.RunAsync(arguments, cancellation.Token));
    return 0;
}
catch (MethodLookupException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}
catch (FileNotFoundException exception)
{
    Console.Error.WriteLine(exception.Message);
    return 1;
}
catch (OperationCanceledException)
{
    Console.Error.WriteLine("Cancelled.");
    return 130;
}

namespace CallTrail.Cli
{
    internal static class Cli
    {
        /// <summary>Loads the solution, builds the tree and renders it.</summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        public static async Task<string> RunAsync(CliArguments arguments, CancellationToken cancellationToken)
        {
            var (workspace, solution) = await WorkspaceLoader.LoadAsync(arguments.SolutionPath, Console.Error, cancellationToken);
            using (workspace)
            {
                var tree = arguments.Endpoint is { } endpoint
                    ? await CallTreeBuilder.BuildAsync(
                        solution,
                        await EndpointLocator.FindAsync(solution, endpoint, cancellationToken),
                        arguments.Options,
                        cancellationToken)
                    : await CallTreeBuilder.BuildAsync(
                        solution,
                        await MethodLocator.FindAsync(solution, arguments.MethodName!, cancellationToken),
                        arguments.Options,
                        cancellationToken);
                ICallTreeRenderer renderer = arguments.Format == OutputFormat.Mermaid
                    ? new MermaidRenderer()
                    : new TextRenderer();
                return renderer.Render(tree);
            }
        }
    }
}
