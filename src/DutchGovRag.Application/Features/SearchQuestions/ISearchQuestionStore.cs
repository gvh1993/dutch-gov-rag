namespace DutchGovRag.Application.Features.SearchQuestions;

/// <summary>Stores questions in plain language next to the chunk that answers them. Only search uses them (ADR 23).</summary>
public interface ISearchQuestionStore
{
    /// <summary>Gets every chunk that has no questions yet, of laws and of internal documents.</summary>
    Task<IReadOnlyList<ChunkWithoutQuestions>> GetChunksWithoutQuestionsAsync(CancellationToken cancellationToken);

    /// <summary>Adds the questions to a chunk. Does nothing when a new import has replaced the chunk in the meantime.</summary>
    Task AddAsync(long chunkId, IReadOnlyList<EmbeddedQuestion> questions, CancellationToken cancellationToken);
}

/// <param name="Id">Identifies the chunk until its document is imported again.</param>
/// <param name="Text">The text that the questions are about.</param>
public sealed record ChunkWithoutQuestions(long Id, string Text);

/// <summary>A question with the vector that represents its meaning.</summary>
public sealed record EmbeddedQuestion(string Text, ReadOnlyMemory<float> Embedding);
