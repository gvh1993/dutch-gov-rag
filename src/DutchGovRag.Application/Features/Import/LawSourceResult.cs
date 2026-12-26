using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.Application.Features.Import;

/// <summary>What the public source has for a law on a date.</summary>
public abstract record LawSourceResult
{
    private LawSourceResult()
    {
    }

    /// <param name="Law">The version in force.</param>
    /// <param name="Fingerprint">Changes whenever the source changes the text, also when it corrects a version afterwards.</param>
    public sealed record Found(Law Law, string Fingerprint) : LawSourceResult;

    /// <summary>The version in force is the one that the caller already knows.</summary>
    public sealed record Unchanged : LawSourceResult;

    /// <summary>The source knows the law, but it is repealed, or not in force yet.</summary>
    public sealed record NotInForce : LawSourceResult;

    /// <summary>The source does not know the law.</summary>
    public sealed record Unknown : LawSourceResult;
}
