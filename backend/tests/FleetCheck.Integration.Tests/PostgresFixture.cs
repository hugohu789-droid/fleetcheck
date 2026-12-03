using Testcontainers.PostgreSql;

namespace FleetCheck.Integration.Tests;

/// <summary>A real PostgreSQL in Docker (Testcontainers), shared by the tests of one class.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    // Same major version as Neon in production.
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder("postgres:17-alpine").Build();

    public string ConnectionString => _container.GetConnectionString();

    public Task InitializeAsync() => _container.StartAsync();

    public Task DisposeAsync() => _container.DisposeAsync().AsTask();
}
