using System.Globalization;
using CallTrail.Core.Analysis;

namespace CallTrail.Cli;

/// <summary>Output formats the CLI can print.</summary>
internal enum OutputFormat
{
    Text,
    Mermaid,
}

/// <summary>The parsed command line of <c>calltrail tree</c>. Either the method or the endpoint is set, not both.</summary>
internal sealed record CliArguments(
    string SolutionPath,
    string? MethodName,
    string? Endpoint,
    OutputFormat Format,
    CallTreeOptions Options)
{
    public const string Usage =
        """
        Usage:
          calltrail tree --solution <path.sln|.slnx|.csproj>
                         (--method <Namespace.Type.Method[(params)]> | --endpoint "<METHOD> <route>")
                         [--format text|mermaid] [--max-depth <n>] [--no-external]

        Options:
          --solution     Solution or project to load. It must be restored (dotnet restore).
          --method       Full name of the method to start from, e.g. App.Controllers.OrdersController.Get.
                         Add parameter types to pick an overload: App.OrdersController.Get(int).
          --endpoint     HTTP endpoint to start from, e.g. "GET /api/orders/{id}".
          --format       Output format. Default: text.
          --max-depth    Call levels shown below the method. Default: 10.
          --no-external  Leave out calls into framework and NuGet assemblies.
        """;

    /// <summary>Parses the arguments, or returns the reason they are invalid.</summary>
    public static (CliArguments? Arguments, string? Error) Parse(IReadOnlyList<string> args)
    {
        if (args.Count == 0 || args[0] != "tree")
        {
            return (null, "Expected the command 'tree'.");
        }

        string? solution = null;
        string? method = null;
        string? endpoint = null;
        var format = OutputFormat.Text;
        var options = CallTreeOptions.Default;

        for (var i = 1; i < args.Count; i++)
        {
            var name = args[i];
            if (name == "--no-external")
            {
                options = options with { IncludeExternalCalls = false };
                continue;
            }

            if (i + 1 >= args.Count)
            {
                return (null, $"Missing a value after '{name}'.");
            }

            var value = args[++i];
            switch (name)
            {
                case "--solution":
                    solution = value;
                    break;
                case "--method":
                    method = value;
                    break;
                case "--endpoint":
                    endpoint = value;
                    break;
                case "--format" when Enum.TryParse<OutputFormat>(value, ignoreCase: true, out var parsed):
                    format = parsed;
                    break;
                case "--format":
                    return (null, $"Unknown format '{value}'. Use text or mermaid.");
                case "--max-depth" when int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var depth):
                    options = options with { MaxDepth = depth };
                    break;
                case "--max-depth":
                    return (null, $"--max-depth must be a whole number of 0 or more, not '{value}'.");
                default:
                    return (null, $"Unknown option '{name}'.");
            }
        }

        if (solution is null || (method is null) == (endpoint is null))
        {
            return (null, "--solution and one of --method and --endpoint are required.");
        }

        return (new CliArguments(solution, method, endpoint, format, options), null);
    }
}
