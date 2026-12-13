namespace CallTrail.Core.Tests.Infrastructure;

/// <summary>Test classes in this collection share one loaded fixture solution.</summary>
[CollectionDefinition(Name)]
public sealed class FixtureCollection : ICollectionFixture<FixtureWorkspace>
{
    public const string Name = "Fixtures";
}
