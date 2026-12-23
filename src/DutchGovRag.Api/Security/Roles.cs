namespace DutchGovRag.Api.Security;

/// <summary>The roles that the API knows. The identity provider decides who has them, in the claim <c>roles</c>.</summary>
internal static class Roles
{
    /// <summary>May import and replace laws.</summary>
    public const string LawImporter = "law-importer";

    /// <summary>May import and replace internal documents, and decides who may read them. Does not give the right to read.</summary>
    public const string DocumentImporter = "document-importer";
}
