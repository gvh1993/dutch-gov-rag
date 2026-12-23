using System.Security.Claims;
using DutchGovRag.Application.Features.Search;

namespace DutchGovRag.ServiceDefaults.Security;

public static class ReaderExtensions
{
    /// <summary>
    /// Gets who is asking from the token of the login server. The groups come from the claim <c>groups</c>, never from the request
    /// itself. Without that claim a user only finds what everyone may read. Users without an id share one limit.
    /// </summary>
    public static Reader ToReader(this ClaimsPrincipal user) => new(
        user.FindFirst("sub")?.Value ?? "", [.. user.FindAll("groups").Select(claim => claim.Value)]);
}
