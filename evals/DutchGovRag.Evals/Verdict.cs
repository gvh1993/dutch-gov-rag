namespace DutchGovRag.Evals;

/// <summary>What the judge says about an answer: one check for every expected point, in the same order.</summary>
internal sealed record Verdict(IReadOnlyList<PointCheck> Points)
{
    /// <summary>The judge only checks points. The grade follows from them in code, so the same checks always give the same grade.</summary>
    public Grade Grade => ToGrade([.. Points.Select(point => point.Present)]);

    /// <param name="present">Whether the answer contains each expected point, the core first.</param>
    public static Grade ToGrade(IReadOnlyList<bool> present) =>
        !present[0] ? Grade.Wrong
        : present.All(isPresent => isPresent) ? Grade.Correct
        : Grade.Partial;
}

/// <param name="Quote">The words of the answer that cover the point best. The judge must look for them before it decides.</param>
/// <param name="Present">Whether the answer contains the point.</param>
internal sealed record PointCheck(string Quote, bool Present);

internal enum Grade
{
    /// <summary>The core is missing or wrong, or the question was not answered.</summary>
    Wrong,

    /// <summary>The core is right, but another point is missing.</summary>
    Partial,

    /// <summary>Every expected point is there.</summary>
    Correct,
}
