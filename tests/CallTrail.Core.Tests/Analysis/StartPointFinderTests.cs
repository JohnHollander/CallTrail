using CallTrail.Core.Analysis;
using CallTrail.Core.Tests.Infrastructure;
using Microsoft.CodeAnalysis;

namespace CallTrail.Core.Tests.Analysis;

[Collection(FixtureCollection.Name)]
public class StartPointFinderTests
{
    private readonly FixtureWorkspace _fixture;

    public StartPointFinderTests(FixtureWorkspace fixture)
    {
        _fixture = fixture;
    }

    [Theory]
    [InlineData("OrderEndpoints.cs", "/{id:int}", "/minimal/orders/{id:int}", "GetOrder")]
    [InlineData("OrderEndpoints.cs", "WithName", "/minimal/orders/{id:int}", "GetOrder")]
    [InlineData("OrderEndpoints.cs", "service.Get(id);\r\n            return", "/minimal/orders/{id}/total", null)]
    [InlineData("Program.cs", "MapGet", "/health", null)]
    [InlineData("OrdersController.cs", "_service.Get(id)", "/api/Orders/{id:int}", "Get")]
    public async Task Finds_the_endpoint_at_the_position(string fileName, string text, string route, string? method)
    {
        var start = await FindAsync(fileName, text);

        Assert.NotNull(start);
        Assert.Equal(route, Assert.Single(start.Endpoints).RouteTemplate);
        if (method is null)
        {
            Assert.Equal(MethodKind.AnonymousFunction, start.Method.MethodKind);
        }
        else
        {
            Assert.Equal(method, start.Method.Name);
        }
    }

    [Theory]
    [InlineData("OrderEndpoints.cs", "app.MapGroup", "MapOrders")]
    [InlineData("OrderEndpoints.cs", "MapPost(\"/variable\"", "MapOrders")]
    [InlineData("Orders.cs", "_repository.Find(id)", "Get")]
    public async Task Elsewhere_the_enclosing_method_is_used(string fileName, string text, string method)
    {
        var start = await FindAsync(fileName, text);

        Assert.NotNull(start);
        Assert.Equal(method, start.Method.Name);
        Assert.Empty(start.Endpoints);
    }

    [Fact]
    public async Task Returns_null_outside_a_method_and_an_endpoint() =>
        Assert.Null(await FindAsync("Program.cs", "app.Run()"));

    private async Task<StartPoint?> FindAsync(string fileName, string text)
    {
        var document = _fixture.Solution.Projects
            .Single(p => p.Name == "WebApiSample")
            .Documents
            .Single(d => Path.GetFileName(d.FilePath) == fileName);

        // The fixture may be checked out with either kind of line ending.
        var source = (await document.GetTextAsync()).ToString();
        var offset = source.IndexOf(source.Contains('\r') ? text : text.Replace("\r", string.Empty), StringComparison.Ordinal);
        Assert.True(offset >= 0, $"'{text}' does not occur in {fileName}.");
        return await StartPointFinder.FindAsync(document, offset + 1);
    }
}
