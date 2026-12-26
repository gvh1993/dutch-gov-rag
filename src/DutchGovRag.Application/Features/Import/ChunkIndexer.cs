using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Makes chunks searchable: gives each one an embedding and stores them with the groups that may read them.</summary>
public sealed class ChunkIndexer(
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    QuestionWriter questionWriter,
    IChunkWriter chunkWriter,
    ImportOptions options)
{
    /// <summary>Chunks per request to the embedding model. Small enough to finish well within a timeout on a CPU.</summary>
    private const int BatchSize = 16;

    /// <summary>Replaces all chunks of a law or document; see <see cref="IChunkWriter.ReplaceAsync"/>.</summary>
    /// <returns>The number of questions that were written.</returns>
    public async Task<int> IndexAsync(
        string documentId, IReadOnlyList<string> readerGroups, string? sourceFingerprint, IReadOnlyList<DocumentChunk> chunks,
        CancellationToken cancellationToken)
    {
        var embedded = new List<EmbeddedChunk>(chunks.Count);

        foreach (var batch in chunks.Chunk(BatchSize))
        {
            var embeddings = await embeddingGenerator.GenerateAsync(batch.Select(chunk => chunk.Text), cancellationToken: cancellationToken);
            foreach (var (chunk, embedding) in batch.Zip(embeddings))
            {
                embedded.Add(new EmbeddedChunk(chunk, embedding.Vector)
                {
                    Questions = options.WriteQuestions ? await WriteQuestionsAsync(chunk, cancellationToken) : [],
                });
            }
        }

        await chunkWriter.ReplaceAsync(documentId, readerGroups, sourceFingerprint, embedded, cancellationToken);

        return embedded.Sum(chunk => chunk.Questions.Count);
    }

    private async Task<IReadOnlyList<EmbeddedQuestion>> WriteQuestionsAsync(DocumentChunk chunk, CancellationToken cancellationToken)
    {
        var questions = await questionWriter.WriteAsync(chunk, cancellationToken);
        if (questions.Count == 0)
        {
            return [];
        }

        var embeddings = await embeddingGenerator.GenerateAsync(questions, cancellationToken: cancellationToken);

        return [.. questions.Zip(embeddings, (question, embedding) => new EmbeddedQuestion(question, embedding.Vector))];
    }
}
