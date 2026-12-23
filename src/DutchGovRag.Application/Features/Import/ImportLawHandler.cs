using DutchGovRag.Domain.Legislation;
using Microsoft.Extensions.AI;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Makes a law searchable: reads the version in force, splits it, and stores the chunks with their embeddings.</summary>
public sealed class ImportLawHandler(
    ILawSource lawSource,
    IEmbeddingGenerator<string, Embedding<float>> embeddingGenerator,
    QuestionWriter questionWriter,
    IChunkWriter chunkWriter,
    ImportOptions options,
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

        var chunks = LawChunker.Split(law);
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

        await chunkWriter.ReplaceAsync(law.Id, embedded, cancellationToken);

        return new ImportedLaw(law.Title, law.ValidFrom, law.Articles.Count, chunks.Count, embedded.Sum(chunk => chunk.Questions.Count));
    }

    private async Task<IReadOnlyList<EmbeddedQuestion>> WriteQuestionsAsync(LawChunk chunk, CancellationToken cancellationToken)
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
