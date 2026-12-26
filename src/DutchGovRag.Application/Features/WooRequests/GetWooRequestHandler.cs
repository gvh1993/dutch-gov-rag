namespace DutchGovRag.Application.Features.WooRequests;

/// <summary>Gets one request with its mail and its log.</summary>
public sealed class GetWooRequestHandler(IWooRequestStore store)
{
    public async Task<GetWooRequestResult> HandleAsync(Guid id, CancellationToken cancellationToken) =>
        await store.FindAsync(id, cancellationToken) is { } request
            ? new GetWooRequestResult.Found(request)
            : new GetWooRequestResult.NotFound();
}
