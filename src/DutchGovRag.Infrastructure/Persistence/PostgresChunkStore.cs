using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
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
        await using var command = dataSource.CreateCommand($$"""
            -- IF NOT EXISTS does not protect against two instances that start at the same time.
            SELECT pg_advisory_xact_lock(1);

            CREATE EXTENSION IF NOT EXISTS vector;

            -- A law or an internal document. No default for reader_groups: whoever adds one has to say who may read it.
            CREATE TABLE IF NOT EXISTS documents (
                id            text PRIMARY KEY,
                reader_groups text[] NOT NULL
            );

            -- A database from before the internal documents only has laws, which everyone may read. When both tables exist,
            -- an older version ran in between and created an old table again. That one is left alone.
            DO $migration$
            BEGIN
                IF to_regclass('law_chunks') IS NOT NULL AND to_regclass('chunks') IS NULL THEN
                    INSERT INTO documents (id, reader_groups) SELECT DISTINCT law_id, '{{{Reader.Everyone}}}'::text[] FROM law_chunks;
                    ALTER TABLE law_chunks RENAME TO chunks;
                    ALTER TABLE chunks RENAME COLUMN law_id TO document_id;
                    ALTER TABLE chunks ADD FOREIGN KEY (document_id) REFERENCES documents (id) ON DELETE CASCADE;
                    ALTER INDEX ix_law_chunks_law_id RENAME TO ix_chunks_document_id;
                END IF;
            END
            $migration$;

            CREATE TABLE IF NOT EXISTS chunks (
                id          bigint GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
                document_id text NOT NULL REFERENCES documents (id) ON DELETE CASCADE,
                citation    text NOT NULL,
                text        text NOT NULL,
                source      text NOT NULL,
                embedding   vector({{OllamaModels.EmbeddingDimensions}}) NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_chunks_document_id ON chunks (document_id);

            -- Stays empty unless the import writes questions.
            CREATE TABLE IF NOT EXISTS chunk_questions (
                chunk_id  bigint NOT NULL REFERENCES chunks (id) ON DELETE CASCADE,
                question  text NOT NULL,
                embedding vector({{OllamaModels.EmbeddingDimensions}}) NOT NULL
            );

            CREATE INDEX IF NOT EXISTS ix_chunk_questions_chunk_id ON chunk_questions (chunk_id);
            """);

        await command.ExecuteNonQueryAsync(cancellationToken);
    }

    public async Task ReplaceAsync(
        string documentId, IReadOnlyList<string> readerGroups, IReadOnlyList<EmbeddedChunk> chunks, CancellationToken cancellationToken)
    {
        await using var connection = await dataSource.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var batch = new NpgsqlBatch(connection, transaction);

        // Also locks the row until the end of the transaction. Two simultaneous imports of a document would otherwise both
        // insert their chunks.
        batch.BatchCommands.Add(new NpgsqlBatchCommand("""
            INSERT INTO documents (id, reader_groups) VALUES ($1, $2)
            ON CONFLICT (id) DO UPDATE SET reader_groups = EXCLUDED.reader_groups
            """)
        {
            Parameters = { new() { Value = documentId }, new() { Value = readerGroups.ToArray() } },
        });
        batch.BatchCommands.Add(new NpgsqlBatchCommand("DELETE FROM chunks WHERE document_id = $1")
        {
            Parameters = { new() { Value = documentId } },
        });

        foreach (var embedded in chunks)
        {
            var chunk = embedded.Chunk;
            batch.BatchCommands.Add(new NpgsqlBatchCommand(
                "INSERT INTO chunks (document_id, citation, text, source, embedding) VALUES ($1, $2, $3, $4, $5::real[]::vector)")
            {
                Parameters =
                {
                    new() { Value = documentId },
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
                    INSERT INTO chunk_questions (chunk_id, question, embedding)
                    VALUES (currval(pg_get_serial_sequence('chunks', 'id')), $1, $2::real[]::vector)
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
        ReadOnlyMemory<float> embedding, Reader reader, int limit, CancellationToken cancellationToken)
    {
        // <=> is the cosine distance. Without a vector index PostgreSQL compares every chunk: exact, and fast enough
        // for thousands of chunks (ADR 3). A chunk is as close as its text or its closest question.
        // && is true when the two lists share a group. The filter runs before the ranking, so a chunk that the reader may
        // not see never takes the place of one that they may.
        await using var command = dataSource.CreateCommand("""
            WITH readable AS (
                SELECT chunks.id, chunks.embedding
                FROM chunks
                JOIN documents ON documents.id = chunks.document_id
                WHERE documents.reader_groups && $2
            ),
            nearest AS (
                SELECT chunk_id, min(distance) AS distance
                FROM (
                    SELECT id AS chunk_id, embedding <=> $1::real[]::vector AS distance FROM readable
                    UNION ALL
                    SELECT chunk_id, chunk_questions.embedding <=> $1::real[]::vector
                    FROM chunk_questions
                    JOIN readable ON readable.id = chunk_questions.chunk_id
                ) AS distances
                GROUP BY chunk_id
                ORDER BY distance
                LIMIT $3
            )
            SELECT citation, text, source, 1 - distance AS similarity
            FROM nearest
            JOIN chunks ON chunks.id = nearest.chunk_id
            ORDER BY distance
            """);
        command.Parameters.Add(new() { Value = embedding.ToArray() });
        command.Parameters.Add(new() { Value = (string[])[Reader.Everyone, .. reader.Groups] });
        command.Parameters.Add(new() { Value = limit });

        var results = new List<SearchResult>();
        await using var rows = await command.ExecuteReaderAsync(cancellationToken);
        while (await rows.ReadAsync(cancellationToken))
        {
            var chunk = new DocumentChunk(rows.GetString(0), rows.GetString(1), new Uri(rows.GetString(2)));
            results.Add(new SearchResult(chunk, rows.GetDouble(3)));
        }

        return results;
    }
}
