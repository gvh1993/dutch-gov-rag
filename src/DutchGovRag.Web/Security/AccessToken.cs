namespace DutchGovRag.Web.Security;

/// <summary>The access token of the user who sent the current request, or null when the session at the login server has ended.</summary>
internal sealed class AccessToken
{
    public string? Value { get; set; }
}
