using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Makes chunks searchable: gives each one an embedding and stores them with the groups that may read them.</summary>
public sealed class ChunkIndexer(IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator, IChunkWriter chunkWriter)
{
    /// <summary>Chunks per request to the embedding model. Small enough to finish well within a timeout on a CPU.</summary>
    private const int BatchSize = 16;

    /// <summary>Replaces all chunks of a law or document; see <see cref="IChunkWriter.ReplaceAsync"/>.</summary>
    public async Task IndexAsync(
        string documentId, IReadOnlyList<string> readerGroups, string? sourceFingerprint, IReadOnlyList<DocumentChunk> chunks,
        CancellationToken cancellationToken)
    {
        var embedded = new List<EmbeddedChunk>(chunks.Count);

        foreach (var batch in chunks.Chunk(BatchSize))
        {
            var embeddings = await embeddingGenerator.GenerateAsync(batch.Select(chunk => chunk.Text), cancellationToken: cancellationToken);
            embedded.AddRange(batch.Zip(embeddings, (chunk, embedding) => new EmbeddedChunk(chunk, embedding.Vector)));
        }

        await chunkWriter.ReplaceAsync(documentId, readerGroups, sourceFingerprint, embedded, cancellationToken);
    }
}
