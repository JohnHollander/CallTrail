using System;
using System.Collections.Immutable;
using System.Text;
using CallTrail.Core.Model;

namespace CallTrail.Core.Rendering;

/// <summary>
/// Renders a <see cref="CallTree"/> as an indented plain-text tree.
/// </summary>
/// <example>
/// <code>
/// OrdersController.Get(int)  [GET /api/orders/{id}]
/// └── OrderService.GetOrder(int)
///     └── [interface] IOrderRepository.Find(int)
///         ├── SqlOrderRepository.Find(int)
///         └── InMemoryOrderRepository.Find(int)
/// </code>
/// </example>
public sealed class TextRenderer : ICallTreeRenderer
{
    private const string Branch = "├── ";
    private const string LastBranch = "└── ";
    private const string Pipe = "│   ";
    private const string Blank = "    ";

    /// <inheritdoc />
    public string Render(CallTree tree)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }

        var output = new StringBuilder();
        output.Append(NodeLabel(tree.Root));
        if (!tree.Endpoints.IsEmpty)
        {
            output.Append("  [").Append(RenderText.Endpoints(tree.Endpoints)).Append(']');
        }

        output.Append('\n');
        AppendEdges(output, tree.Root.Children, indent: string.Empty);
        return output.ToString();
    }

    private static void AppendEdges(StringBuilder output, ImmutableArray<CallEdge> edges, string indent)
    {
        for (var i = 0; i < edges.Length; i++)
        {
            var isLast = i == edges.Length - 1;
            AppendEdge(output, edges[i], indent, isLast);
        }
    }

    private static void AppendEdge(StringBuilder output, CallEdge edge, string indent, bool isLast)
    {
        var prefix = indent + (isLast ? LastBranch : Branch);
        var childIndent = indent + (isLast ? Blank : Pipe);

        if (RenderText.IsPlainCall(edge))
        {
            AppendNode(output, edge.Targets[0], prefix, childIndent);
            return;
        }

        AppendLine(output, prefix + "[" + RenderText.KindLabel(edge.Kind) + "] " + edge.CalledMember);
        if (edge.Targets.IsEmpty)
        {
            AppendLine(output, childIndent + LastBranch + "(" + RenderText.NoTargets(edge.Kind) + ")");
            return;
        }

        for (var i = 0; i < edge.Targets.Length; i++)
        {
            var isLastTarget = i == edge.Targets.Length - 1;
            AppendNode(
                output,
                edge.Targets[i],
                childIndent + (isLastTarget ? LastBranch : Branch),
                childIndent + (isLastTarget ? Blank : Pipe));
        }
    }

    private static void AppendNode(StringBuilder output, CallNode node, string prefix, string childIndent)
    {
        AppendLine(output, prefix + NodeLabel(node));
        AppendEdges(output, node.Children, childIndent);
    }

    private static string NodeLabel(CallNode node) => node.FullName + RenderText.FlagSuffix(node.Flags);

    private static void AppendLine(StringBuilder output, string line) => output.Append(line).Append('\n');
}
