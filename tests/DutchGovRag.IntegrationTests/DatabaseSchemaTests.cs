using AwesomeAssertions;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace DutchGovRag.IntegrationTests;

/// <summary>The local database survives an update of the application, so the schema has to convert an older one.</summary>
[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class DatabaseSchemaTests(RagApiFactory factory)
{
    private const string OldTable = """
        CREATE EXTENSION IF NOT EXISTS vector;
        CREATE TABLE law_chunks (
            id        bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            law_id    text NOT NULL,
            citation  text NOT NULL,
            text      text NOT NULL,
            source    text NOT NULL,
            embedding vector(1024) NOT NULL
        );
        CREATE INDEX ix_law_chunks_law_id ON law_chunks (law_id);
        INSERT INTO law_chunks (law_id, citation, text, source, embedding)
        SELECT 'BWBR0000030', 'Oude wet, Artikel ' || number, 'Tekst', 'https://wetten.overheid.nl', array_fill(1, ARRAY[1024])::vector
        FROM generate_series(1, 2) AS number;
        """;

    [Test]
    public async Task CreateSchema_GivenDatabaseWithOnlyLaws_ShouldKeepThemReadableForEveryone()
    {
        await using var database = await CreateDatabaseAsync("schema_old");
        await ExecuteAsync(database, OldTable);

        await using var api = StartApi(database);

        (await ReadAsync(database, "SELECT reader_groups[1] FROM documents WHERE id = 'BWBR0000030'")).Should().Be("everyone");
        (await ReadAsync(database, "SELECT count(*) FROM chunks WHERE document_id = 'BWBR0000030'")).Should().Be(2L);
    }

    [Test]
    public async Task CreateSchema_GivenOldVersionRanInBetween_ShouldStillStart()
    {
        await using var database = await CreateDatabaseAsync("schema_both");
        await using (StartApi(database))
        {
        }

        await ExecuteAsync(database, OldTable);

        await using var api = StartApi(database);

        (await ReadAsync(database, "SELECT count(*) FROM chunks")).Should().Be(0L);
    }

    private async Task<NpgsqlDataSource> CreateDatabaseAsync(string name)
    {
        await ExecuteAsync(factory.Services.GetRequiredService<NpgsqlDataSource>(), $"CREATE DATABASE {name}");

        return NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(factory.ConnectionString) { Database = name });
    }

    /// <summary>The API creates or converts the schema when it starts.</summary>
    private WebApplicationFactory<Program> StartApi(NpgsqlDataSource database)
    {
        var connection = new NpgsqlConnectionStringBuilder(factory.ConnectionString)
        {
            Database = new NpgsqlConnectionStringBuilder(database.ConnectionString).Database,
        };
        var api = factory.WithWebHostBuilder(builder => builder.UseSetting("ConnectionStrings:ragdb", connection.ConnectionString));
        _ = api.Server;

        return api;
    }

    private static async Task ExecuteAsync(NpgsqlDataSource database, string sql)
    {
        await using var command = database.CreateCommand(sql);
        await command.ExecuteNonQueryAsync();
    }

    private static async Task<object?> ReadAsync(NpgsqlDataSource database, string sql)
    {
        await using var command = database.CreateCommand(sql);

        return await command.ExecuteScalarAsync();
    }
}
