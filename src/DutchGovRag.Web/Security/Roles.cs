namespace DutchGovRag.Web.Security;

/// <summary>The roles that these pages know. The identity provider decides who has them, in the claim <c>roles</c>.</summary>
internal static class Roles
{
    /// <summary>May read the mails with Woo requests, and approve or reject what is recorded about them.</summary>
    public const string WooOfficer = "woo-officer";
}
