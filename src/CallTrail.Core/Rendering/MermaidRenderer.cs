using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CallTrail.Core.Model;

namespace CallTrail.Core.Rendering;

/// <summary>
/// Renders a <see cref="CallTree"/> as a Mermaid flowchart.
/// </summary>
/// <remarks>
/// Every occurrence of a method gets its own Mermaid node (<c>n0</c>, <c>n1</c>, ... in depth-first order),
/// so the diagram has the same shape as the tree. Interface, virtual and delegate calls get a hexagon
/// for the called member, with dotted arrows to each candidate target.
/// </remarks>
public sealed class MermaidRenderer : ICallTreeRenderer
{
    /// <inheritdoc />
    public string Render(CallTree tree)
    {
        if (tree is null)
        {
            throw new ArgumentNullException(nameof(tree));
        }

        return new Writer().Write(tree);
    }

    /// <summary>Holds the state of one render, so the renderer itself stays stateless.</summary>
    private sealed class Writer
    {
        private const string Indent = "    ";

        private static readonly (string Name, string Style)[] _classes =
        {
            ("external", "fill:#eeeeee,stroke:#999999,color:#555555"),
            ("recursive", "stroke-dasharray:5 5"),
            ("depthLimit", "stroke-dasharray:2 2"),
            ("unresolved", "fill:#fff4e5,stroke:#d08000"),
        };

        private readonly StringBuilder _output = new();
        private readonly Dictionary<string, List<string>> _nodesByClass = new();
        private int _nextId;

        public string Write(CallTree tree)
        {
            _output.Append("flowchart TD\n");

            var rootLabel = NodeLabel(tree.Root);
            if (!tree.Endpoints.IsEmpty)
            {
                rootLabel = Escape(RenderText.Endpoints(tree.Endpoints)) + "<br/>" + rootLabel;
            }

            var rootId = DeclareNode(rootLabel, "[\"", "\"]");
            AddClasses(rootId, tree.Root.Flags);
            WriteEdges(rootId, tree.Root);
            WriteClasses();
            return _output.ToString();
        }

        private void WriteEdges(string fromId, CallNode from)
        {
            foreach (var edge in from.Children)
            {
                if (RenderText.IsPlainCall(edge))
                {
                    var targetId = WriteNode(edge.Targets[0]);
                    Line(fromId + " --> " + targetId);
                    WriteEdges(targetId, edge.Targets[0]);
                    continue;
                }

                var memberId = DeclareNode(Escape(edge.CalledMember), "{{\"", "\"}}");
                Line(fromId + " -->|" + RenderText.KindLabel(edge.Kind) + "| " + memberId);

                if (edge.Targets.IsEmpty)
                {
                    var noTargetId = DeclareNode(Escape(RenderText.NoTargets(edge.Kind)), "[\"", "\"]");
                    AddClass(noTargetId, "unresolved");
                    Line(memberId + " -.-> " + noTargetId);
                    continue;
                }

                foreach (var target in edge.Targets)
                {
                    var targetId = WriteNode(target);
                    Line(memberId + " -.-> " + targetId);
                    WriteEdges(targetId, target);
                }
            }
        }

        private string WriteNode(CallNode node)
        {
            var id = DeclareNode(NodeLabel(node), "[\"", "\"]");
            AddClasses(id, node.Flags);
            return id;
        }

        private string DeclareNode(string escapedLabel, string open, string close)
        {
            var id = "n" + _nextId++;
            Line(id + open + escapedLabel + close);
            return id;
        }

        private void AddClasses(string id, NodeFlags flags)
        {
            if (flags.HasFlag(NodeFlags.External))
            {
                AddClass(id, "external");
            }

            if (flags.HasFlag(NodeFlags.Recursive))
            {
                AddClass(id, "recursive");
            }

            if (flags.HasFlag(NodeFlags.DepthLimitReached))
            {
                AddClass(id, "depthLimit");
            }
        }

        private void AddClass(string id, string className)
        {
            if (!_nodesByClass.TryGetValue(className, out var ids))
            {
                ids = new List<string>();
                _nodesByClass.Add(className, ids);
            }

            ids.Add(id);
        }

        private void WriteClasses()
        {
            foreach (var (name, style) in _classes.Where(c => _nodesByClass.ContainsKey(c.Name)))
            {
                Line("classDef " + name + " " + style);
                Line("class " + string.Join(",", _nodesByClass[name]) + " " + name);
            }
        }

        private void Line(string text) => _output.Append(Indent).Append(text).Append('\n');

        private static string NodeLabel(CallNode node) => Escape(node.FullName + RenderText.FlagSuffix(node.Flags));

        /// <summary>Replaces characters that Mermaid would treat as syntax or HTML inside a quoted label.</summary>
        private static string Escape(string text) => text
            .Replace("\"", "#quot;")
            .Replace("<", "#lt;")
            .Replace(">", "#gt;");
    }
}
