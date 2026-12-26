namespace DutchGovRag.Application.Features.Import;

/// <summary>A chunk with the vector that represents its meaning.</summary>
public sealed record EmbeddedChunk(DocumentChunk Chunk, ReadOnlyMemory<float> Embedding)
{
    /// <summary>Questions that the chunk answers, to find it by; empty unless <see cref="ImportOptions.WriteQuestions"/> is on.</summary>
    public IReadOnlyList<EmbeddedQuestion> Questions { get; init; } = [];
}

/// <summary>A question that a chunk answers, with the vector that represents its meaning.</summary>
public sealed record EmbeddedQuestion(string Text, ReadOnlyMemory<float> Embedding);
