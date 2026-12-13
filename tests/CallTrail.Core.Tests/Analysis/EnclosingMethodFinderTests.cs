using CallTrail.Core.Analysis;
using CallTrail.Core.Tests.Infrastructure;
using Microsoft.CodeAnalysis;

namespace CallTrail.Core.Tests.Analysis;

[Collection(FixtureCollection.Name)]
public class EnclosingMethodFinderTests
{
    private readonly FixtureWorkspace _fixture;

    public EnclosingMethodFinderTests(FixtureWorkspace fixture)
    {
        _fixture = fixture;
    }

    [Theory]
    [InlineData("OrderController.cs", "Audit.Write(\"Loaded order\")", "Get")]
    [InlineData("OrderController.cs", "public string Get(int id)", "Get")]
    [InlineData("Order.cs", "Id = id;", ".ctor")]
    [InlineData("Order.cs", "Quantity > Threshold()", "get_IsLarge")]
    [InlineData("Order.cs", "IsLarge ? \"large\"", "Describe")]
    [InlineData("Pipeline.cs", "v => Double(v)", "Run")]
    [InlineData("Pipeline.cs", "Double(1)", "Helper")]
    public async Task Finds_the_innermost_method_at_the_position(string fileName, string textAtCaret, string expectedMethod)
    {
        var (document, position) = await FindAsync(fileName, textAtCaret);

        var method = await EnclosingMethodFinder.FindAsync(document, position);

        Assert.NotNull(method);
        Assert.Equal(expectedMethod, method.Name);
    }

    [Theory]
    [InlineData("OrderController.cs", "private readonly OrderService _service")]
    [InlineData("OrderController.cs", "namespace SimpleCalls")]
    public async Task Returns_null_outside_a_method(string fileName, string textAtCaret)
    {
        var (document, position) = await FindAsync(fileName, textAtCaret);

        Assert.Null(await EnclosingMethodFinder.FindAsync(document, position));
    }

    [Fact]
    public async Task A_position_past_the_end_is_clamped()
    {
        var (document, _) = await FindAsync("Audit.cs", "Console.WriteLine");
        var length = (await document.GetTextAsync()).Length;

        Assert.Null(await EnclosingMethodFinder.FindAsync(document, length + 100));
    }

    /// <summary>The fixture document and the offset of <paramref name="text"/> in it (plus one, inside the text).</summary>
    private async Task<(Document Document, int Position)> FindAsync(string fileName, string text)
    {
        var document = _fixture.Solution.Projects
            .SelectMany(p => p.Documents)
            .Single(d => Path.GetFileName(d.FilePath) == fileName);
        var source = (await document.GetTextAsync()).ToString();
        var offset = source.IndexOf(text, StringComparison.Ordinal);
        Assert.True(offset >= 0, $"'{text}' does not occur in {fileName}.");
        return (document, offset + 1);
    }
}
