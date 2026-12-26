using System.Runtime.CompilerServices;

namespace DutchGovRag.Application.Features.Import;

/// <summary>Keeps the imported laws up to date: replaces each one whose text at the source is not the stored one.</summary>
public sealed class RefreshLawsHandler(IImportedLaws importedLaws, LawIndexer indexer)
{
    /// <summary>
    /// Checks every imported law, one after the other. A result comes as soon as its law is ready, because a large law
    /// can take minutes. A law that fails does not stop the others.
    /// </summary>
    public async IAsyncEnumerable<RefreshLawResult> HandleAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var law in await importedLaws.GetAllAsync(cancellationToken))
        {
            yield return await RefreshAsync(law, cancellationToken);
        }
    }

    private async Task<RefreshLawResult> RefreshAsync(ImportedLaw law, CancellationToken cancellationToken)
    {
        try
        {
            switch (await indexer.ReadAsync(law.Id, law.Fingerprint, cancellationToken))
            {
                case LawSourceResult.Found { Law.Articles.Count: 0 }:
                    return new RefreshLawResult.WithoutArticles(law.Id);

                case LawSourceResult.Found found:
                    var indexed = await indexer.IndexAsync(found, cancellationToken);
                    return new RefreshLawResult.Refreshed(law.Id, found.Law.Title, found.Law.ValidFrom, indexed.ChunkCount);

                case LawSourceResult.Unchanged:
                    return new RefreshLawResult.Unchanged(law.Id);

                case LawSourceResult.NotInForce:
                    await indexer.ClearAsync(law.Id, cancellationToken);
                    return new RefreshLawResult.NotInForce(law.Id);

                default:
                    return new RefreshLawResult.Unknown(law.Id);
            }
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            return new RefreshLawResult.Failed(law.Id, exception);
        }
    }
}
