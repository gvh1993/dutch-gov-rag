namespace DutchGovRag.Application.Features.Import;

/// <summary>A chunk with the vector that represents its meaning.</summary>
public sealed record EmbeddedChunk(DocumentChunk Chunk, ReadOnlyMemory<float> Embedding);
