using CallTrail.Core.Rendering;
using CallTrail.Core.Tests.Infrastructure;

namespace CallTrail.Core.Tests.Rendering;

public class MermaidRendererTests
{
    private readonly MermaidRenderer _renderer = new();

    [Fact]
    public void SingleMethod() =>
        SnapshotAssert.Matches(_renderer.Render(SampleTrees.SingleMethod()), "Mermaid.SingleMethod.mmd");

    [Fact]
    public void DirectCallsWithBranches() =>
        SnapshotAssert.Matches(_renderer.Render(SampleTrees.DirectCallsWithBranches()), "Mermaid.DirectCallsWithBranches.mmd");

    [Fact]
    public void Dispatch() =>
        SnapshotAssert.Matches(_renderer.Render(SampleTrees.Dispatch()), "Mermaid.Dispatch.mmd");

    [Fact]
    public void Flags() =>
        SnapshotAssert.Matches(_renderer.Render(SampleTrees.Flags()), "Mermaid.Flags.mmd");

    [Fact]
    public void Endpoint() =>
        SnapshotAssert.Matches(_renderer.Render(SampleTrees.Endpoint()), "Mermaid.Endpoint.mmd");

    [Fact]
    public void Rendering_twice_gives_identical_output()
    {
        var tree = SampleTrees.Dispatch();
        Assert.Equal(_renderer.Render(tree), _renderer.Render(tree));
    }

    [Fact]
    public void Null_tree_throws() =>
        Assert.Throws<ArgumentNullException>(() => _renderer.Render(null!));
}
