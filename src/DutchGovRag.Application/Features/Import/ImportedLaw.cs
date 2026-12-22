namespace DutchGovRag.Application.Features.Import;

/// <summary>Summary of an imported law.</summary>
public sealed record ImportedLaw(string Title, DateOnly ValidFrom, int ArticleCount, int ChunkCount);
