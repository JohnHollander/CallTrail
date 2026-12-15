using System.Text;
using CallTrail.Core.Model;
using CallTrail.Core.Rendering;
using CallTrail.Core.Tests.Infrastructure;

namespace CallTrail.Core.Tests.Rendering;

public class CallTreeOutlineTests
{
    [Fact]
    public void DirectCallsWithBranches() =>
        SnapshotAssert.Matches(Describe(SampleTrees.DirectCallsWithBranches()), "Outline.DirectCallsWithBranches.txt");

    [Fact]
    public void Dispatch() =>
        SnapshotAssert.Matches(Describe(SampleTrees.Dispatch()), "Outline.Dispatch.txt");

    [Fact]
    public void Flags() =>
        SnapshotAssert.Matches(Describe(SampleTrees.Flags()), "Outline.Flags.txt");

    [Fact]
    public void Endpoint() =>
        SnapshotAssert.Matches(Describe(SampleTrees.Endpoint()), "Outline.Endpoint.txt");

    [Fact]
    public void Root_navigates_to_its_declaration_and_has_no_call_site()
    {
        var root = CallTreeOutline.Build(SampleTrees.SingleMethod());

        Assert.Null(root.CallSite);
        Assert.Equal(root.Declaration, root.NavigationTarget);
    }

    [Fact]
    public void External_method_navigates_to_its_call_site()
    {
        var root = CallTreeOutline.Build(SampleTrees.Flags());
        var external = root.Children.Single(r => r.Flags.HasFlag(NodeFlags.External));

        Assert.Null(external.Declaration);
        Assert.NotNull(external.CallSite);
        Assert.Equal(external.CallSite, external.NavigationTarget);
    }

    [Fact]
    public void Calls_have_a_kind_and_only_dispatched_calls_are_explained()
    {
        var root = CallTreeOutline.Build(SampleTrees.Dispatch());

        Assert.Null(root.CallKind);
        Assert.Null(root.Explanation);
        Assert.Equal(
            [CallKind.Interface, CallKind.Interface, CallKind.Virtual, CallKind.Delegate],
            root.Children.Select(r => r.CallKind));
        Assert.Equal("Interface call. Any of the implementations below may run.", root.Children[0].Explanation);
        Assert.Equal("Interface call. No implementation was found in the solution.", root.Children[1].Explanation);
        Assert.StartsWith("Virtual call.", root.Children[2].Explanation);
        Assert.StartsWith("Delegate call.", root.Children[3].Explanation);

        var candidate = root.Children[0].Children[0];
        Assert.Null(candidate.CallKind);
        Assert.Equal(CallKind.Direct, Assert.Single(candidate.Children).CallKind);
    }

    [Fact]
    public void Flags_are_explained()
    {
        var root = CallTreeOutline.Build(SampleTrees.Flags());

        Assert.StartsWith("Recursive:", root.Children[0].Children[0].Explanation);
        Assert.StartsWith("Depth limit reached:", root.Children[1].Children[0].Explanation);
        Assert.StartsWith("Framework or NuGet method.", root.Children[2].Explanation);
        Assert.Null(root.Children[3].Explanation);
    }

    [Fact]
    public void Null_tree_throws() =>
        Assert.Throws<ArgumentNullException>(() => CallTreeOutline.Build(null!));

    /// <summary>One line per row: indentation, kind, label, and where the row navigates to.</summary>
    private static string Describe(CallTree tree)
    {
        var output = new StringBuilder();
        Append(output, CallTreeOutline.Build(tree), depth: 0);
        return output.ToString();
    }

    private static void Append(StringBuilder output, OutlineRow row, int depth)
    {
        output.Append(new string(' ', depth * 2))
            .Append(row.Kind).Append(": ").Append(row.Label)
            .Append("  -> ").Append(Where(row.NavigationTarget))
            .Append('\n');
        foreach (var child in row.Children)
        {
            Append(output, child, depth + 1);
        }
    }

    private static string Where(SourceLocation? location) =>
        location is null ? "(nowhere)" : Path.GetFileName(location.FilePath) + ":" + location.Line;
}
