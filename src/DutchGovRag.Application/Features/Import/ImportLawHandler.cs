using DutchGovRag.Domain.Legislation;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Makes a law searchable: reads the version in force, splits it, and stores the chunks with their embeddings.</summary>
public sealed class ImportLawHandler(
    ILawSource lawSource,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    IChunkWriter chunkWriter,
    TimeProvider timeProvider)
{
    /// <summary>Chunks per request to the embedding model. Small enough to finish well within a timeout on a CPU.</summary>
    private const int BatchSize = 16;

    private static readonly TimeZoneInfo DutchTime = TimeZoneInfo.FindSystemTimeZoneById("Europe/Amsterdam");

    /// <summary>Imports a law. A previous import of the same law is replaced.</summary>
    /// <returns>What was imported, or null when the law is unknown or not in force today.</returns>
    public async Task<ImportedLaw?> HandleAsync(BwbId id, CancellationToken cancellationToken)
    {
        // Laws take effect at midnight in the Netherlands, not in UTC.
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), DutchTime).DateTime);

        var law = await lawSource.GetInForceAsync(id, today, cancellationToken);
        if (law is null)
        {
            return null;
        }

        var chunks = DocumentChunker.Split(law);
        var embedded = new List<EmbeddedChunk>(chunks.Count);

        foreach (var batch in chunks.Chunk(BatchSize))
        {
            var embeddings = await embeddingGenerator.GenerateAsync(batch.Select(chunk => chunk.Text), cancellationToken: cancellationToken);
            embedded.AddRange(batch.Zip(embeddings, (chunk, embedding) => new EmbeddedChunk(chunk, embedding.Vector)));
        }

        await chunkWriter.ReplaceAsync(law.Id, embedded, cancellationToken);

        return new ImportedLaw(law.Title, law.ValidFrom, law.Articles.Count, chunks.Count);
    }
}
