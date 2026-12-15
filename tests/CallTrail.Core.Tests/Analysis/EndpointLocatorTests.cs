using CallTrail.Core.Analysis;
using CallTrail.Core.Model;
using CallTrail.Core.Rendering;
using CallTrail.Core.Tests.Infrastructure;
using Microsoft.CodeAnalysis;

namespace CallTrail.Core.Tests.Analysis;

[Collection(FixtureCollection.Name)]
public class EndpointLocatorTests
{
    private readonly FixtureWorkspace _fixture;

    public EndpointLocatorTests(FixtureWorkspace fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Finds_all_controller_and_minimal_api_endpoints()
    {
        var all = await EndpointLocator.FindAllAsync(_fixture.Solution);

        var lines = all.Select(e => $"{Assert.Single(e.Endpoints).HttpMethod} {e.Endpoints[0].RouteTemplate}  {e.Method.ContainingType.Name}.{HandlerName(e.Method)}\n");
        SnapshotAssert.Matches(string.Concat(lines), "WebApiSample.Endpoints.txt");
    }

    [Theory]
    [InlineData("GET /api/orders/{id}", "Get")]
    [InlineData("get api/Orders/{id:int}/", "Get")]
    [InlineData("PATCH /api/orders/{id}/update", "UpdateAsync")]
    [InlineData("GET /minimal/orders/{id}", "GetOrder")]
    [InlineData("DELETE /api/orders/any", "Any")]
    public async Task Finds_an_endpoint_by_method_and_route(string endpoint, string expectedMethod)
    {
        var start = await EndpointLocator.FindAsync(_fixture.Solution, endpoint);

        Assert.Equal(expectedMethod, start.Method.Name);
        Assert.Single(start.Endpoints);
    }

    [Fact]
    public async Task Unknown_endpoint_lists_the_ones_that_exist()
    {
        var exception = await Assert.ThrowsAsync<MethodLookupException>(
            () => EndpointLocator.FindAsync(_fixture.Solution, "GET /nope"));

        Assert.Contains("GET /api/Orders/{id:int}  (OrdersController.Get(int))", exception.Message);
    }

    [Fact]
    public async Task Text_without_a_route_is_rejected()
    {
        var exception = await Assert.ThrowsAsync<MethodLookupException>(
            () => EndpointLocator.FindAsync(_fixture.Solution, "GET"));

        Assert.Contains("is not an endpoint", exception.Message);
    }

    [Fact]
    public async Task A_lambda_can_be_the_root_of_a_tree()
    {
        var start = await EndpointLocator.FindAsync(_fixture.Solution, "GET /minimal/orders/{id}/total");
        var tree = await CallTreeBuilder.BuildAsync(_fixture.Solution, start, new CallTreeOptions(MaxDepth: 2));

        SnapshotAssert.Matches(new TextRenderer().Render(tree), "WebApiSample.Endpoint.Lambda.txt");
    }

    [Fact]
    public async Task A_controller_action_gets_all_its_endpoints()
    {
        var tree = await _fixture.BuildAsync("WebApiSample.OrdersController.UpdateAsync");

        Assert.Equal(
            [
                new EndpointInfo("PUT", "/api/Orders/{id}"),
                new EndpointInfo("PATCH", "/api/Orders/{id}"),
                new EndpointInfo("PUT", "/api/Orders/{id}/Update"),
                new EndpointInfo("PATCH", "/api/Orders/{id}/Update"),
            ],
            tree.Endpoints.AsEnumerable());
    }

    [Theory]
    [InlineData("WebApiSample.OrderService.Get")]
    [InlineData("WebApiSample.OrdersController.Helper")]
    [InlineData("WebApiSample.ConventionalController.Save")]
    [InlineData("SimpleCalls.OrderController.Get")]
    public async Task Other_methods_have_no_endpoints(string method)
    {
        var tree = await _fixture.BuildAsync(method);

        Assert.Empty(tree.Endpoints);
    }

    private static string HandlerName(IMethodSymbol method) =>
        method.MethodKind == MethodKind.AnonymousFunction ? "lambda" : method.Name;
}
