using DutchGovRag.Application.Features.Import;

namespace DutchGovRag.Application.Features.Search;

/// <param name="Chunk">The text that was found and its source.</param>
/// <param name="Similarity">Cosine similarity of the question with the text, or with a question written for it when that is closer; 1 means the same direction.</param>
public sealed record SearchResult(DocumentChunk Chunk, double Similarity);
