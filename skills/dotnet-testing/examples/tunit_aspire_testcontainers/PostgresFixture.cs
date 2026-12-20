// MIT License - Original .NET 10 pinned PostgreSQL Testcontainers fixture skeleton
using Testcontainers.PostgreSql;
using TUnit.Core.Interfaces;

namespace Contoso.Testing.Integration;

public sealed class PostgresFixture : IAsyncInitializer, IAsyncDisposable
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:16.8-alpine")
        .WithDatabase("orders_test")
        .Build();

    public string ConnectionString => _container.GetConnectionString();

    public Task InitializeAsync() => _container.StartAsync();

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
