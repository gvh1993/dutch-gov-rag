using System.Net;
using AwesomeAssertions;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace DutchGovRag.IntegrationTests;

/// <summary>The local database survives an update of the application, so migrations have to work on an older one.</summary>
[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class DatabaseSchemaTests(RagApiFactory factory)
{
    /// <summary>The tables as the application made them before there were migrations.</summary>
    private const string TablesWithoutMigrations = """
        CREATE EXTENSION IF NOT EXISTS vector;
        CREATE TABLE documents (
            id            text PRIMARY KEY,
            reader_groups text[] NOT NULL
        );
        CREATE TABLE chunks (
            id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
            document_id text NOT NULL REFERENCES documents (id) ON DELETE CASCADE,
            citation    text NOT NULL,
            text        text NOT NULL,
            source      text NOT NULL,
            embedding   vector(1024) NOT NULL
        );
        CREATE INDEX ix_chunks_document_id ON chunks (document_id);
        INSERT INTO documents VALUES ('BWBR0000030', '{everyone}');
        INSERT INTO chunks (document_id, citation, text, source, embedding)
        SELECT 'BWBR0000030', 'Oude wet, Artikel ' || number, 'Tekst', 'https://wetten.overheid.nl', array_fill(1, ARRAY[1024])::vector
        FROM generate_series(1, 2) AS number;
        """;

    /// <summary>Everything that a migration can depend on: columns, constraints and indexes, with their names.</summary>
    private const string DescribeSchema = """
        SELECT string_agg(line, E'\n' ORDER BY line) FROM (
            SELECT attrelid::regclass || ' ' || attname || ' ' || format_type(atttypid, atttypmod) || ' ' || attnotnull || ' ' || attidentity::text AS line
            FROM pg_attribute WHERE attrelid IN ('documents'::regclass, 'chunks'::regclass) AND attnum > 0 AND NOT attisdropped
            UNION ALL
            SELECT conname || ' ' || pg_get_constraintdef(oid) FROM pg_constraint WHERE conrelid IN ('documents'::regclass, 'chunks'::regclass) AND contype <> 'n'
            UNION ALL
            SELECT 'sequence ' || pg_get_serial_sequence('chunks', 'id')
            UNION ALL
            SELECT indexdef FROM pg_indexes WHERE tablename IN ('documents', 'chunks')
        ) AS lines
        """;

    /// <summary>Renaming the table did not rename these.</summary>
    private const string NamesFromBeforeInternalDocuments = """
        ALTER TABLE chunks RENAME CONSTRAINT chunks_pkey TO law_chunks_pkey;
        ALTER SEQUENCE chunks_id_seq RENAME TO law_chunks_id_seq;
        """;

    [Test]
    [Arguments("new_names", "")]
    [Arguments("old_names", NamesFromBeforeInternalDocuments)]
    public async Task Migrate_GivenDatabaseFromBeforeMigrations_ShouldKeepItsLawsAndGetTheSameSchema(string name, string rename)
    {
        await using var old = await CreateDatabaseAsync($"schema_{name}");
        await using var empty = await CreateDatabaseAsync($"schema_{name}_empty");
        await ExecuteAsync(old, TablesWithoutMigrations + rename);

        // Twice, because the second start finds the migration in its history.
        await using (StartApi(old))
        {
        }

        await using var api = StartApi(old);
        await using var other = StartApi(empty);

        using var client = api.CreateClient();
        (await client.GetStringAsync("/search?question=tekst")).Should().Contain("Oude wet, Artikel 1").And.Contain("Oude wet, Artikel 2");
        (await ReadAsync(old, DescribeSchema)).Should().NotBeNull().And.Be(await ReadAsync(empty, DescribeSchema));
    }

    [Test]
    public async Task Migrate_GivenInstancesThatStartTogether_ShouldNotFail()
    {
        await using var database = await CreateDatabaseAsync("schema_together");
        await ExecuteAsync(database, TablesWithoutMigrations);

        var instances = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => StartApi(database))));

        foreach (var instance in instances)
        {
            await instance.DisposeAsync();
        }

        const string CountMigrations = "SELECT count(*) FROM \"__EFMigrationsHistory\"";
        var expected = await ReadAsync(factory.Services.GetRequiredService<NpgsqlDataSource>(), CountMigrations);
        (await ReadAsync(database, CountMigrations)).Should().Be(expected);
        (await ReadAsync(database, "SELECT count(*) FROM chunks")).Should().Be(2L);
    }

    /// <summary>An instance that waited connected before the type of the embeddings existed, and must still know it.</summary>
    [Test]
    public async Task Migrate_GivenEmptyDatabaseAndInstancesThatStartTogether_ShouldLetAllOfThemSearch()
    {
        await using var database = await CreateDatabaseAsync("schema_together_empty");

        var instances = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => StartApi(database))));

        foreach (var instance in instances)
        {
            using var client = instance.CreateClient();
            (await client.GetAsync("/search?question=tekst")).StatusCode.Should().Be(HttpStatusCode.OK);
            await instance.DisposeAsync();
        }
    }

    private async Task<NpgsqlDataSource> CreateDatabaseAsync(string name)
    {
        await ExecuteAsync(factory.Services.GetRequiredService<NpgsqlDataSource>(), $"CREATE DATABASE {name}");

        return NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(factory.ConnectionString) { Database = name });
    }

    /// <summary>The API migrates the database when it starts.</summary>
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
