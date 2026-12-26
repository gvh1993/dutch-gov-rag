namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>Lists the requests, with what needs a review at the top and the nearest deadline first.</summary>
public sealed class ListWooRequestsHandler(IWooRequestStore store)
{
    public Task<IReadOnlyList<WooRequestSummary>> HandleAsync(CancellationToken cancellationToken) => store.ListAsync(cancellationToken);
}
