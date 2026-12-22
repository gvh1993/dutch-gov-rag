using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Stores chunks for search.</summary>
public interface IChunkWriter
{
    /// <summary>Replaces all chunks of a law at once, so a search never sees a mix of two versions.</summary>
    Task ReplaceAsync(BwbId lawId, IReadOnlyList<EmbeddedChunk> chunks, CancellationToken cancellationToken);
}
