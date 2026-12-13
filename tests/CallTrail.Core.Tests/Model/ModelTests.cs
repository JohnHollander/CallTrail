using System.Collections.Immutable;
using CallTrail.Core.Model;

namespace CallTrail.Core.Tests.Model;

public class ModelTests
{
    private static readonly SourceLocation _location = new("C:/src/App/Foo.cs", 1, 1);

    [Fact]
    public void CallNode_with_default_children_has_empty_children()
    {
        var node = new CallNode(new NodeId("Foo.Bar()"), "Foo", "Bar()", _location, NodeFlags.None, default);

        Assert.False(node.Children.IsDefault);
        Assert.Empty(node.Children);
    }

    [Fact]
    public void CallEdge_with_default_targets_has_empty_targets()
    {
        var edge = new CallEdge(CallKind.Delegate, "Action.Invoke()", _location, default);

        Assert.False(edge.Targets.IsDefault);
        Assert.Empty(edge.Targets);
    }

    [Fact]
    public void CallNode_FullName_combines_type_and_method()
    {
        var node = new CallNode(new NodeId("id"), "OrderService", "GetOrder(int)", null, NodeFlags.None, ImmutableArray<CallEdge>.Empty);

        Assert.Equal("OrderService.GetOrder(int)", node.FullName);
    }

    [Fact]
    public void NodeId_ToString_returns_value() =>
        Assert.Equal("M:App.Foo.Bar", new NodeId("M:App.Foo.Bar").ToString());
}
