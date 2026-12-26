using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Knows which laws were imported before.</summary>
public interface IImportedLaws
{
    Task<IReadOnlyList<ImportedLaw>> GetAllAsync(CancellationToken cancellationToken);
}

/// <param name="Id">The law.</param>
/// <param name="Fingerprint">That of the stored text. Null when it is not known, or when the law has no text now.</param>
public sealed record ImportedLaw(BwbId Id, string? Fingerprint);
