using CallTrail.Core.Analysis;
using CallTrail.Core.Model;
using CallTrail.Core.Rendering;
using CallTrail.Core.Tests.Infrastructure;

namespace CallTrail.Core.Tests.Analysis;

[Collection(FixtureCollection.Name)]
public class CallTreeBuilderTests
{
    private readonly FixtureWorkspace _fixture;
    private readonly TextRenderer _text = new();

    public CallTreeBuilderTests(FixtureWorkspace fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Direct_calls_with_branches_static_and_framework_calls()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.OrderController.Get");
        SnapshotAssert.Matches(_text.Render(tree), "SimpleCalls.OrderController.Get.txt");
    }

    [Fact]
    public async Task External_calls_can_be_left_out()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.OrderController.Get", new CallTreeOptions(IncludeExternalCalls: false));
        SnapshotAssert.Matches(_text.Render(tree), "SimpleCalls.OrderController.Get.NoExternal.txt");
    }

    [Fact]
    public async Task Lambda_calls_belong_to_the_method_and_local_functions_are_nodes()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.Pipeline.Run");
        SnapshotAssert.Matches(_text.Render(tree), "SimpleCalls.Pipeline.Run.txt");
    }

    [Fact]
    public async Task Direct_recursion_is_marked_and_not_expanded()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.Recursion.Factorial");
        SnapshotAssert.Matches(_text.Render(tree), "SimpleCalls.Recursion.Factorial.txt");
    }

    [Fact]
    public async Task Indirect_recursion_is_marked_and_not_expanded()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.Recursion.IsEven");
        SnapshotAssert.Matches(_text.Render(tree), "SimpleCalls.Recursion.IsEven.txt");
    }

    [Fact]
    public async Task Depth_limit_stops_expansion_and_is_marked()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.Levels.Level1", new CallTreeOptions(MaxDepth: 2));
        SnapshotAssert.Matches(_text.Render(tree), "SimpleCalls.Levels.Level1.Depth2.txt");
    }

    [Fact]
    public async Task Depth_limit_zero_shows_only_the_root()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.Levels.Level1", new CallTreeOptions(MaxDepth: 0));

        Assert.Empty(tree.Root.Children);
        Assert.Equal(NodeFlags.DepthLimitReached, tree.Root.Flags);
    }

    [Fact]
    public async Task A_method_without_calls_is_not_marked_at_the_depth_limit()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.Levels.Level5", new CallTreeOptions(MaxDepth: 0));

        Assert.Equal(NodeFlags.None, tree.Root.Flags);
    }

    [Fact]
    public async Task Interface_delegate_and_dynamic_calls_are_marked()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.Dispatcher.Send");
        SnapshotAssert.Matches(_text.Render(tree), "SimpleCalls.Dispatcher.Send.txt");

        Assert.Equal([CallKind.Interface, CallKind.Delegate], tree.Root.Children.Select(e => e.Kind));
        Assert.Empty(tree.Root.Children[1].Targets);
    }

    [Fact]
    public async Task Dynamic_call_is_an_edge_without_targets()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.Dispatcher.SendDynamic");

        var edge = Assert.Single(tree.Root.Children);
        Assert.Equal("target.Run", edge.CalledMember);
        Assert.Empty(edge.Targets);
    }

    [Fact]
    public async Task Nodes_point_at_their_declaration_and_edges_at_the_call_site()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.OrderController.Get");

        var controllerFile = Path.Combine(FixtureWorkspace.FixturesDirectory(), "SimpleCalls", "OrderController.cs");
        var serviceFile = Path.Combine(FixtureWorkspace.FixturesDirectory(), "SimpleCalls", "OrderService.cs");
        Assert.Equal(Position(controllerFile, "Get(int id)"), tree.Root.Location);

        var loadCall = tree.Root.Children[0];
        Assert.Equal(Position(controllerFile, "Load(id)"), loadCall.CallSite);
        Assert.Equal(Position(serviceFile, "Load(int id)"), loadCall.Targets[0].Location);
    }

    [Fact]
    public async Task External_nodes_have_no_location()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.Audit.Write");

        var console = Assert.Single(tree.Root.Children).Targets[0];
        Assert.Equal("Console.WriteLine(string)", console.FullName);
        Assert.Equal(NodeFlags.External, console.Flags);
        Assert.Null(console.Location);
    }

    [Fact]
    public async Task Node_ids_are_stable_documentation_ids()
    {
        var tree = await _fixture.BuildAsync("SimpleCalls.OrderController.Get");

        Assert.Equal("M:SimpleCalls.OrderController.Get(System.Int32)", tree.Root.Id.Value);
    }

    [Fact]
    public async Task Same_input_gives_the_same_tree()
    {
        var first = await _fixture.BuildAsync("SimpleCalls.OrderController.Get");
        var second = await _fixture.BuildAsync("SimpleCalls.OrderController.Get");

        Assert.Equal(new MermaidRenderer().Render(first), new MermaidRenderer().Render(second));
    }

    [Fact]
    public async Task Cancellation_is_respected()
    {
        var method = await MethodLocator.FindAsync(_fixture.Solution, "SimpleCalls.OrderController.Get");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => CallTreeBuilder.BuildAsync(_fixture.Solution, method, CallTreeOptions.Default, cancellation.Token));
    }

    [Fact]
    public async Task Negative_max_depth_is_rejected()
    {
        var method = await MethodLocator.FindAsync(_fixture.Solution, "SimpleCalls.OrderController.Get");

        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => CallTreeBuilder.BuildAsync(_fixture.Solution, method, new CallTreeOptions(MaxDepth: -1)));
    }

    /// <summary>The 1-based position of the first occurrence of <paramref name="text"/> in a fixture file.</summary>
    private static SourceLocation Position(string filePath, string text)
    {
        var lines = File.ReadAllLines(filePath);
        for (var i = 0; i < lines.Length; i++)
        {
            var column = lines[i].IndexOf(text, StringComparison.Ordinal);
            if (column >= 0)
            {
                return new SourceLocation(filePath, i + 1, column + 1);
            }
        }

        throw new InvalidOperationException($"'{text}' does not occur in '{filePath}'.");
    }
}
