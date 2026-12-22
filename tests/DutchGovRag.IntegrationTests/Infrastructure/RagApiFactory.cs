using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;
using TUnit.Core.Interfaces;

namespace DutchGovRag.IntegrationTests.Infrastructure;

/// <summary>Starts one PostgreSQL container with pgvector and one API host for the whole test session.</summary>
public sealed class RagApiFactory : WebApplicationFactory<Program>, IAsyncInitializer
{
    // Same image as the Aspire AppHost uses.
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("pgvector/pgvector:1.0.0-pg18").Build();

    public Task InitializeAsync() => _database.StartAsync();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:ragdb", _database.GetConnectionString());
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}
