using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Domain.Legislation;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>Stores and searches chunks in PostgreSQL with pgvector, through Entity Framework Core (ADR 14).</summary>
internal sealed class PostgresChunkStore(IDbContextFactory<RagDbContext> contextFactory) : IChunkWriter, IChunkSearch, IImportedLaws
{
    public async Task ReplaceAsync(
        string documentId, IReadOnlyList<string> readerGroups, string? sourceFingerprint, IReadOnlyList<EmbeddedChunk> chunks,
        CancellationToken cancellationToken)
    {
        try
        {
            await TryReplaceAsync(documentId, readerGroups, sourceFingerprint, chunks, cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Another import added the same new document in the meantime. Now it exists, so replace it.
            await TryReplaceAsync(documentId, readerGroups, sourceFingerprint, chunks, cancellationToken);
        }
    }

    public async Task<IReadOnlyList<SearchResult>> FindNearestAsync(
        ReadOnlyMemory<float> embedding, Reader reader, int limit, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var question = new Vector(embedding);

        // The filter on readers is part of the query and runs before the ranking, so a chunk that the reader may not see
        // never takes the place of one that they may. The written questions go through the same filter.
        var readable = ReadableBy(context, reader);
        var texts = readable
            .Select(chunk => new { ChunkId = chunk.Id, Distance = chunk.Embedding.CosineDistance(question) });
        var questions = readable
            .SelectMany(chunk => chunk.Questions)
            .Select(written => new { written.ChunkId, Distance = written.Embedding.CosineDistance(question) });

        // Without a vector index PostgreSQL compares every chunk: exact, and fast enough for thousands of chunks (ADR 3).
        // A chunk is as close as its text or its closest question.
        var rows = await texts.Concat(questions)
            .GroupBy(candidate => candidate.ChunkId)
            .Select(candidates => new { ChunkId = candidates.Key, Distance = candidates.Min(candidate => candidate.Distance) })
            .OrderBy(nearest => nearest.Distance)
            .Take(limit)
            .Join(context.Chunks, nearest => nearest.ChunkId, chunk => chunk.Id,
                (nearest, chunk) => new { chunk.Citation, chunk.Text, chunk.Source, nearest.Distance })
            .OrderBy(row => row.Distance)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new SearchResult(new DocumentChunk(row.Citation, row.Text, new Uri(row.Source)), 1 - row.Distance))];
    }

    public async Task<IReadOnlyList<DocumentChunk>> FindByCitationAsync(string citation, Reader reader, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        var rows = await ReadableBy(context, reader)
            .Where(chunk => chunk.Citation == citation)
            .OrderBy(chunk => chunk.DocumentId).ThenBy(chunk => chunk.Id)
            .Select(chunk => new { chunk.Citation, chunk.Text, chunk.Source })
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new DocumentChunk(row.Citation, row.Text, new Uri(row.Source)))];
    }

    public async Task<IReadOnlyList<ImportedLaw>> GetAllAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        var documents = await context.Documents
            .OrderBy(document => document.Id)
            .Select(document => new { document.Id, document.SourceFingerprint })
            .ToListAsync(cancellationToken);

        // An internal document can never have the id of a law; see DocumentId.
        return [.. documents
            .Where(document => BwbId.IsValid(document.Id))
            .Select(document => new ImportedLaw(new BwbId(document.Id), document.SourceFingerprint))];
    }

    /// <summary>The chunks of documents that share a group with the reader. Every query for text starts here (ADR 10).</summary>
    private static IQueryable<StoredChunk> ReadableBy(RagDbContext context, Reader reader)
    {
        string[] groups = [Reader.Everyone, .. reader.Groups];

        return context.Chunks.Where(chunk => chunk.Document!.ReaderGroups.Any(group => groups.Contains(group)));
    }

    private async Task TryReplaceAsync(
        string documentId, IReadOnlyList<string> readerGroups, string? sourceFingerprint, IReadOnlyList<EmbeddedChunk> chunks,
        CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        await using var transaction = await context.Database.BeginTransactionAsync(cancellationToken);
        var groups = readerGroups.ToArray();

        // Also locks the row until the end of the transaction. Two simultaneous imports of a document would otherwise both
        // insert their chunks.
        var updated = await context.Documents
            .Where(document => document.Id == documentId)
            .ExecuteUpdateAsync(
                document => document
                    .SetProperty(entity => entity.ReaderGroups, groups)
                    .SetProperty(entity => entity.SourceFingerprint, sourceFingerprint),
                cancellationToken);
        if (updated == 0)
        {
            context.Documents.Add(new StoredDocument { Id = documentId, ReaderGroups = groups, SourceFingerprint = sourceFingerprint });
            await context.SaveChangesAsync(cancellationToken);
        }

        await context.Chunks.Where(chunk => chunk.DocumentId == documentId).ExecuteDeleteAsync(cancellationToken);
        context.Chunks.AddRange(chunks.Select(chunk => new StoredChunk
        {
            DocumentId = documentId,
            Citation = chunk.Chunk.Citation,
            Text = chunk.Chunk.Text,
            Source = chunk.Chunk.Source.OriginalString,
            Embedding = new Vector(chunk.Embedding),
            Questions = [.. chunk.Questions.Select(question => new StoredQuestion
            {
                Text = question.Text,
                Embedding = new Vector(question.Embedding),
            })],
        }));
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }
}
