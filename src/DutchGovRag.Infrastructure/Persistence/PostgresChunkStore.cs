using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Application.Features.SearchQuestions;
using DutchGovRag.Domain.Legislation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Pgvector;
using Pgvector.EntityFrameworkCore;

namespace DutchGovRag.Infrastructure.Persistence;

/// <summary>Stores and searches chunks in PostgreSQL with pgvector, through Entity Framework Core (ADR 14).</summary>
internal sealed class PostgresChunkStore(IDbContextFactory<RagDbContext> contextFactory, IOptions<SearchQuestionSettings> searchQuestions)
    : IChunkWriter, IChunkSearch, IImportedLaws, ISearchQuestionStore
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

        // Without a vector index PostgreSQL compares every chunk: exact, and fast enough for thousands of chunks (ADR 3).
        // The filter on readers is part of the query and runs before the ranking, so a chunk that the reader may not see
        // never takes the place of one that they may.
        var readable = ReadableBy(context, reader);

        // A question is closer to another question than to a text. So a chunk without questions would lose from every
        // chunk that has them, and the questions only count when all chunks have them (ADR 23).
        var useQuestions = searchQuestions.Value.Enabled && !await readable.AnyAsync(chunk => chunk.Questions.Count == 0, cancellationToken);

        var rows = await readable
            .Select(chunk => new
            {
                chunk.Citation,
                chunk.Text,
                chunk.ArticleText,
                chunk.Source,
                TextDistance = chunk.Embedding.CosineDistance(question),
                // Null when an import has just added a chunk.
                QuestionDistance = useQuestions
                    ? chunk.Questions.Min(searchQuestion => (double?)searchQuestion.Embedding.CosineDistance(question))
                    : null,
            })
            .Select(chunk => new
            {
                chunk.Citation,
                chunk.Text,
                chunk.ArticleText,
                chunk.Source,
                Distance = (chunk.TextDistance + (chunk.QuestionDistance ?? chunk.TextDistance)) / 2,
            })
            .OrderBy(chunk => chunk.Distance)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return [.. rows.Select(row => new SearchResult(
            new DocumentChunk(row.Citation, row.Text, new Uri(row.Source)) { ArticleText = row.ArticleText }, 1 - row.Distance))];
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

    public async Task<ChunkWithoutQuestions?> FindChunkWithoutQuestionsAsync(IReadOnlySet<long> skip, CancellationToken cancellationToken)
    {
        // Entity Framework Core sends an array as one parameter.
        long[] skipped = [.. skip];
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await context.Chunks
            .Where(chunk => chunk.Questions.Count == 0 && !skipped.Contains(chunk.Id))
            .OrderBy(chunk => chunk.Id)
            .Select(chunk => new ChunkWithoutQuestions(chunk.Id, chunk.Text))
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<int> CountChunksWithoutQuestionsAsync(CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);

        return await context.Chunks.CountAsync(chunk => chunk.Questions.Count == 0, cancellationToken);
    }

    public async Task AddAsync(long chunkId, IReadOnlyList<EmbeddedQuestion> questions, CancellationToken cancellationToken)
    {
        await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
        context.SearchQuestions.AddRange(questions.Select(question => new StoredSearchQuestion
        {
            ChunkId = chunkId,
            Text = question.Text,
            Embedding = new Vector(question.Embedding),
        }));

        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            // A new import has replaced the chunk. The chunk that came instead gets its own questions.
        }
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

        // Writing questions takes a model much longer than the rest of an import, so a text that stays the same keeps them.
        // Two chunks can have the same text; one of them is enough.
        var oldChunks = (await context.Chunks
                .AsNoTracking()
                .Include(chunk => chunk.Questions)
                .Where(chunk => chunk.DocumentId == documentId && chunk.Questions.Count > 0)
                .ToListAsync(cancellationToken))
            .DistinctBy(chunk => chunk.Text)
            .ToDictionary(chunk => chunk.Text);

        await context.Chunks.Where(chunk => chunk.DocumentId == documentId).ExecuteDeleteAsync(cancellationToken);
        context.Chunks.AddRange(chunks.Select(chunk => new StoredChunk
        {
            DocumentId = documentId,
            Citation = chunk.Chunk.Citation,
            Text = chunk.Chunk.Text,
            ArticleText = chunk.Chunk.ArticleText,
            Source = chunk.Chunk.Source.OriginalString,
            Embedding = new Vector(chunk.Embedding),
            Questions = oldChunks.TryGetValue(chunk.Chunk.Text, out var old) && IsSameEmbeddingModel(old.Embedding, chunk.Embedding)
                ? [.. old.Questions.Select(question => new StoredSearchQuestion { Text = question.Text, Embedding = question.Embedding })]
                : [],
        }));
        await context.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
    }

    /// <summary>
    /// Compares two embeddings of the same text. One model gives almost the same vector every time, and another model gives
    /// a very different one. The old questions are of no use then, because their embeddings are of the old model too.
    /// </summary>
    private static bool IsSameEmbeddingModel(Vector old, ReadOnlyMemory<float> current)
    {
        var (first, second) = (old.ToArray(), current.ToArray());
        var product = first.Zip(second, (a, b) => (double)a * b).Sum();
        var lengths = Math.Sqrt(first.Sum(value => (double)value * value) * second.Sum(value => (double)value * value));

        return product / lengths > 0.99;
    }
}
