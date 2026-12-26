using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Application.Features.Import;

/// <summary>What came out of the refresh of one law. Every host decides how to show it.</summary>
public abstract record RefreshLawResult
{
    private RefreshLawResult(BwbId id) => Id = id;

    public BwbId Id { get; }

    /// <summary>The source had another text, and it has replaced the stored one.</summary>
    public sealed record Refreshed(BwbId Id, string Title, DateOnly ValidFrom, int ChunkCount) : RefreshLawResult(Id);

    public sealed record Unchanged(BwbId Id) : RefreshLawResult(Id);

    /// <summary>The law is not in force today, for example because it was repealed. It has no text that answers can use.</summary>
    public sealed record NotInForce(BwbId Id) : RefreshLawResult(Id);

    /// <summary>The version in force has no articles that we can read. More likely a change of the format than an empty law, so the stored text stays.</summary>
    public sealed record WithoutArticles(BwbId Id) : RefreshLawResult(Id);

    /// <summary>The source does not know the law any more. That says nothing about the law, so the stored text stays.</summary>
    public sealed record Unknown(BwbId Id) : RefreshLawResult(Id);

    /// <summary>The source, the model or the database failed. The stored text stays, and the next refresh tries again.</summary>
    public sealed record Failed(BwbId Id, Exception Exception) : RefreshLawResult(Id);
}
