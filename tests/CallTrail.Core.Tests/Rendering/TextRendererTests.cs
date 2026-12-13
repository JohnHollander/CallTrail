using CallTrail.Core.Rendering;
using CallTrail.Core.Tests.Infrastructure;

namespace CallTrail.Core.Tests.Rendering;

public class TextRendererTests
{
    private readonly TextRenderer _renderer = new();

    [Fact]
    public void SingleMethod() =>
        SnapshotAssert.Matches(_renderer.Render(SampleTrees.SingleMethod()), "Text.SingleMethod.txt");

    [Fact]
    public void DirectCallsWithBranches() =>
        SnapshotAssert.Matches(_renderer.Render(SampleTrees.DirectCallsWithBranches()), "Text.DirectCallsWithBranches.txt");

    [Fact]
    public void Dispatch() =>
        SnapshotAssert.Matches(_renderer.Render(SampleTrees.Dispatch()), "Text.Dispatch.txt");

    [Fact]
    public void Flags() =>
        SnapshotAssert.Matches(_renderer.Render(SampleTrees.Flags()), "Text.Flags.txt");

    [Fact]
    public void Endpoint() =>
        SnapshotAssert.Matches(_renderer.Render(SampleTrees.Endpoint()), "Text.Endpoint.txt");

    [Fact]
    public void Uses_LF_line_endings_only() =>
        Assert.DoesNotContain("\r", _renderer.Render(SampleTrees.DirectCallsWithBranches()));

    [Fact]
    public void Null_tree_throws() =>
        Assert.Throws<ArgumentNullException>(() => _renderer.Render(null!));
}
