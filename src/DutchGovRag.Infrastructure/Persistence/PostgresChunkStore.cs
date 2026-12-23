using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Domain.Legislation;
using DutchGovRag.Infrastructure.Ollama;
using Npgsql;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>
/// Stores and searches chunks with pgvector. Vectors are sent as <c>real[]</c> and converted by PostgreSQL,
/// so no extra type mapping is needed.
/// </summary>
internal sealed class PostgresChunkStore(NpgsqlDataSource dataSource) : IChunkWriter, IChunkSearch
{
    /// <summary>Creates the extension and table when they do not exist yet.</summary>
    public async Task CreateSchemaAsync(CancellationToken cancellationToken)
    {
        await using var command = dataSource.CreateCommand($"""
            -- IF NOT EXISTS does not protect against two instances that start at the same time.
            SELECT pg_advisory_xact_lock(1);

            CREATE EXTENSION IF NOT EXISTS vector;

            CREATE TABLE IF NOT EXISTS law_chunks (
                id        bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                law_id    text NOT NULL,
                citation  text NOT NULL,
                text      text NOT NULL,
                source    text NOT NULL,
                embedding vector({OllamaModels.EmbeddingDimensions}) NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_law_chunks_law_id ON law_chunks (law_id);

            -- Stays empty unless the import writes questions.
            CREATE TABLE IF NOT EXISTS law_chunk_questions (
                chunk_id  bigint NOT NULL REFERENCES law_chunks (id) ON DELETE CASCADE,
                question  text NOT NULL,
                embedding vector({OllamaModels.EmbeddingDimensions}) NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_law_chunk_questions_chunk_id ON law_chunk_questions (chunk_id);
            """);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task ReplaceAsync(BwbId lawId, IReadOnlyList<EmbeddedChunk> chunks, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(connection, transaction);

        // Two simultaneous imports of a law would otherwise both insert their chunks.
        batch.BatchCommands.Add(new NpgsqlBatchCommand("SELECT pg_advisory_xact_lock(hashtextextended($1, 0))")
        {
            Parameters = { new() { Value = lawId.Value } },
        });
        batch.BatchCommands.Add(new NpgsqlBatchCommand("DELETE FROM law_chunks WHERE law_id = $1")
        {
            Parameters = { new() { Value = lawId.Value } },
        });

        foreach (var embedded in chunks)
        {
            var chunk = embedded.Chunk;
            batch.BatchCommands.Add(new NpgsqlBatchCommand(
                "INSERT INTO law_chunks (law_id, citation, text, source, embedding) VALUES ($1, $2, $3, $4, $5::real[]::vector)")
            {
                Parameters =
                {
                    new() { Value = lawId.Value },
                    new() { Value = chunk.Citation },
                    new() { Value = chunk.Text },
                    new() { Value = chunk.Source.OriginalString },
                    new() { Value = embedded.Embedding.ToArray() },
                },
            });

            foreach (var question in embedded.Questions)
            {
                // currval is the id of the chunk above: it only looks at inserts of this connection.
                batch.BatchCommands.Add(new NpgsqlBatchCommand("""
                    INSERT INTO law_chunk_questions (chunk_id, question, embedding)
                    VALUES (currval(pg_get_serial_sequence('law_chunks', 'id')), $1, $2::real[]::vector)
                    """)
                {
                    Parameters = { new() { Value = question.Text }, new() { Value = question.Embedding.ToArray() } },
                });
            }
        }

        await batch.ExecuteNonQueryAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<SearchResult>> FindNearestAsync(
        ReadOnlyMemory<float> embedding, int limit, CancellationToken cancellationToken)
    {
        // <=> is the cosine distance. Without a vector index PostgreSQL compares every chunk: exact, and fast enough
        // for thousands of chunks (ADR 3). A chunk is as close as its text or its closest question.
        await using var command = dataSource.CreateCommand("""
            WITH nearest AS (
                SELECT chunk_id, min(distance) AS distance
                FROM (
                    SELECT id AS chunk_id, embedding <=> $1::real[]::vector AS distance FROM law_chunks
                    UNION ALL
                    SELECT chunk_id, embedding <=> $1::real[]::vector FROM law_chunk_questions
                ) AS distances
                GROUP BY chunk_id
                ORDER BY distance
                LIMIT $2
            )
            SELECT citation, text, source, 1 - distance AS similarity
            FROM nearest
            JOIN law_chunks ON law_chunks.id = nearest.chunk_id
            ORDER BY distance
            """);
        command.Parameters.Add(new() { Value = embedding.ToArray() });
        command.Parameters.Add(new() { Value = limit });

        var results = new List<SearchResult>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            var chunk = new LawChunk(reader.GetString(0), reader.GetString(1), new Uri(reader.GetString(2)));
            results.Add(new SearchResult(chunk, reader.GetDouble(3)));
        }

        return results;
    }
}
