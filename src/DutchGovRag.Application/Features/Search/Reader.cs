namespace DutchGovRag.Application.Features.Search;

/// <summary>The person or system that asks. Decides which documents a search can return.</summary>
/// <param name="Id">The id of the user at the login server. The limits are counted per id.</param>
/// <param name="Groups">The groups that the login server put in the token.</param>
public sealed record Reader(string Id, IReadOnlyList<string> Groups)
{
    /// <summary>The group that every reader belongs to. Laws are for this group.</summary>
    public const string Everyone = "everyone";
}
