using CallTrail.Core.Analysis;
using CallTrail.Core.Tests.Infrastructure;

namespace CallTrail.Core.Tests.Analysis;

[Collection(FixtureCollection.Name)]
public class MethodLocatorTests
{
    private readonly FixtureWorkspace _fixture;

    public MethodLocatorTests(FixtureWorkspace fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Finds_a_method_by_its_full_name()
    {
        var method = await MethodLocator.FindAsync(_fixture.Solution, "SimpleCalls.OrderController.Get");

        Assert.Equal("Get", method.Name);
        Assert.Equal("OrderController", method.ContainingType.Name);
    }

    [Fact]
    public async Task An_overloaded_name_lists_the_candidates()
    {
        var error = await Assert.ThrowsAsync<MethodLookupException>(
            () => MethodLocator.FindAsync(_fixture.Solution, "SimpleCalls.Overloads.Parse"));

        Assert.Contains("matches 2 methods", error.Message);
        Assert.Contains("SimpleCalls.Overloads.Parse(string)", error.Message);
        Assert.Contains("SimpleCalls.Overloads.Parse(string, int)", error.Message);
    }

    [Theory]
    [InlineData("SimpleCalls.Overloads.Parse(string)", 1)]
    [InlineData("SimpleCalls.Overloads.Parse(string, int)", 2)]
    [InlineData("SimpleCalls.Overloads.Parse( string,int )", 2)]
    public async Task Parameter_types_pick_an_overload(string name, int parameterCount)
    {
        var method = await MethodLocator.FindAsync(_fixture.Solution, name);

        Assert.Equal(parameterCount, method.Parameters.Length);
    }

    [Theory]
    [InlineData("SimpleCalls.OrderController.Missing")]
    [InlineData("OrderController.Get")]
    [InlineData("SimpleCalls.Overloads.Parse(int)")]
    public async Task An_unknown_name_says_what_was_searched_for(string name)
    {
        var error = await Assert.ThrowsAsync<MethodLookupException>(
            () => MethodLocator.FindAsync(_fixture.Solution, name));

        Assert.Contains($"No method '{name}'", error.Message);
    }

    [Fact]
    public async Task An_unbalanced_parameter_list_is_rejected()
    {
        await Assert.ThrowsAsync<MethodLookupException>(
            () => MethodLocator.FindAsync(_fixture.Solution, "SimpleCalls.Overloads.Parse(string"));
    }
}
