using System.Security.Claims;
using DutchGovRag.Application.Features.Search;

namespace DutchGovRag.Api.Security;

internal static class ReaderExtensions
{
    /// <summary>
    /// Gets who is asking from the access token. The groups come from the claim <c>groups</c>, never from the request
    /// itself. Without that claim a user only finds what everyone may read.
    /// </summary>
    public static Reader ToReader(this ClaimsPrincipal user) => new([.. user.FindAll("groups").Select(claim => claim.Value)]);
}
