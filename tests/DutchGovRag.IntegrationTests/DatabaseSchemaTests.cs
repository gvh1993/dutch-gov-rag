using System.Net;
using AwesomeAssertions;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace DutchGovRag.IntegrationTests;

/// <summary>Every instance brings the database to the current schema when it starts.</summary>
[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class DatabaseSchemaTests(RagApiFactory factory)
{
    /// <summary>An instance that waited connected before the type of the embeddings existed, and must still know it.</summary>
    [Test]
    public async Task Migrate_GivenInstancesThatStartTogether_ShouldLetAllOfThemSearch()
    {
        var connectionString = await CreateEmptyDatabaseAsync("schema_together");

        var instances = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => StartApi(connectionString))));

        foreach (var instance in instances)
        {
            using var client = instance.CreateClient();
            (await client.GetAsync("/search?question=tekst")).StatusCode.Should().Be(HttpStatusCode.OK);
            await instance.DisposeAsync();
        }
    }

    private async Task<string> CreateEmptyDatabaseAsync(string name)
    {
        var server = factory.Services.GetRequiredService<NpgsqlDataSource>();
        await using var command = server.CreateCommand($"CREATE DATABASE {name}");
        await command.ExecuteNonQueryAsync();

        return new NpgsqlConnectionStringBuilder(factory.ConnectionString) { Database = name }.ConnectionString;
    }

    private WebApplicationFactory<Program> StartApi(string connectionString)
    {
        var api = factory.WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:ragdb", connectionString));
        _ = api.Server;

        return api;
    }
}
