using CallTrail.Core.Analysis;
using CallTrail.Core.Model;
using CallTrail.Core.Rendering;
using CallTrail.Core.Tests.Infrastructure;

namespace CallTrail.Core.Tests.Analysis;

/// <summary>Which methods interface, virtual and delegate calls may run, tested on the WebApiSample fixture.</summary>
[Collection(FixtureCollection.Name)]
public class CallTargetTests
{
    private readonly FixtureWorkspace _fixture;

    public CallTargetTests(FixtureWorkspace fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public Task Interface_call_lists_all_implementations_and_a_decorator_is_recursive() => MatchesSnapshotAsync("OrderService.Get");

    [Fact]
    public Task Interface_property_is_shown_when_an_implementation_has_code() => MatchesSnapshotAsync("OrderService.Source");

    [Fact]
    public Task Func_argument_is_a_delegate_call_and_lambda_calls_belong_to_the_method() => MatchesSnapshotAsync("OrderService.Sum");

    [Fact]
    public Task Abstract_and_virtual_calls_list_overrides_on_all_levels() => MatchesSnapshotAsync("PriceRule.Apply");

    [Fact]
    public Task Virtual_call_lists_the_member_and_all_overrides() => MatchesSnapshotAsync("Labels.OfShape");

    [Fact]
    public Task Virtual_call_leaves_out_overrides_the_receiver_cannot_have() => MatchesSnapshotAsync("Labels.OfSquare");

    [Fact]
    public Task Virtual_call_on_a_type_without_override_lists_the_inherited_member() => MatchesSnapshotAsync("Labels.OfCircle");

    [Fact]
    public Task Framework_virtual_call_lists_overrides_in_the_solution() => MatchesSnapshotAsync("Labels.TextOfCircle");

    [Fact]
    public Task Generic_interface_call_leaves_out_other_type_arguments() => MatchesSnapshotAsync("Publisher.Created");

    [Fact]
    public Task Generic_interface_call_with_open_type_argument_lists_all() => MatchesSnapshotAsync("Publisher.Any");

    [Fact]
    public Task Default_interface_implementation_is_a_target() => MatchesSnapshotAsync("Dispatch.Greet");

    [Fact]
    public Task Interface_implemented_by_an_abstract_member_lists_the_overrides() => MatchesSnapshotAsync("Dispatch.Export");

    [Fact]
    public Task Framework_interface_lists_implementations_in_the_solution() => MatchesSnapshotAsync("Dispatch.End");

    [Fact]
    public Task Interface_without_implementations_has_no_targets() => MatchesSnapshotAsync("Dispatch.Compare");

    [Fact]
    public Task Recursion_through_an_interface_is_marked() => MatchesSnapshotAsync("Branch.Count");

    [Fact]
    public Task Explicit_base_and_this_constructor_calls_are_shown() => MatchesSnapshotAsync("PriceRules.Create");

    [Fact]
    public async Task Framework_interface_implemented_in_the_solution_is_shown_without_external_calls()
    {
        var options = new CallTreeOptions(IncludeExternalCalls: false);

        var implemented = await _fixture.BuildAsync("WebApiSample.Dispatch.End", options);
        var notImplemented = await _fixture.BuildAsync("WebApiSample.Dispatch.Compare", options);

        Assert.Equal("Session.Dispose()", Assert.Single(Assert.Single(implemented.Root.Children).Targets).FullName);
        Assert.Empty(notImplemented.Root.Children);
    }

    [Fact]
    public async Task Depth_limit_applies_to_interface_targets()
    {
        var tree = await _fixture.BuildAsync("WebApiSample.OrderService.Get", new CallTreeOptions(MaxDepth: 1));

        var targets = Assert.Single(tree.Root.Children).Targets;
        Assert.Equal(3, targets.Length);
        Assert.All(targets, target => Assert.Equal(NodeFlags.DepthLimitReached, target.Flags));
    }

    private async Task MatchesSnapshotAsync(string method)
    {
        var tree = await _fixture.BuildAsync("WebApiSample." + method);
        SnapshotAssert.Matches(new TextRenderer().Render(tree), $"WebApiSample.{method}.txt");
    }
}
