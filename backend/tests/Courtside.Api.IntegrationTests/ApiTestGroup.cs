namespace Courtside.Api.IntegrationTests;

/// <summary>All API tests share one booted app and one test database (booting + migrating per class is slow).</summary>
[CollectionDefinition(nameof(ApiTestGroup))]
public sealed class ApiTestGroup : ICollectionFixture<CourtsideApiFactory>;
