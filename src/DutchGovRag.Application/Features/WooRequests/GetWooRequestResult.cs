using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.Application.Features.WooRequests;

public abstract record GetWooRequestResult
{
    private GetWooRequestResult()
    {
    }

    /// <param name="Request">A copy to show. Changing it does not change what is stored.</param>
    public sealed record Found(WooRequest Request) : GetWooRequestResult;

    public sealed record NotFound : GetWooRequestResult;
}
