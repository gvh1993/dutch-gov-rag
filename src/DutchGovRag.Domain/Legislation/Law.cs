namespace DutchGovRag.Domain.Legislation;

/// <summary>One version of a law, as it applies from <paramref name="ValidFrom"/>. Only contains articles that are in force.</summary>
public sealed record Law(BwbId Id, string Title, DateOnly ValidFrom, IReadOnlyList<Article> Articles);
