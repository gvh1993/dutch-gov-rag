using System.Text.Json;

namespace DutchGovRag.Evals;

/// <summary>
/// A real answer that was checked by hand, from <c>judge-calibration.json</c>. A score from a judge means little until
/// we know how often the judge agrees with these.
/// </summary>
/// <param name="Id">The question that was answered.</param>
/// <param name="Answer">An answer of the assistant.</param>
/// <param name="Present">Whether the answer contains each expected point of the question.</param>
internal sealed record JudgeCalibration(string Id, string Answer, IReadOnlyList<bool> Present)
{
    public static IReadOnlyList<JudgeCalibration> Load()
    {
        using var stream = typeof(JudgeCalibration).Assembly.GetManifestResourceStream("judge-calibration.json")!;

        return JsonSerializer.Deserialize<IReadOnlyList<JudgeCalibration>>(stream, JsonSerializerOptions.Web)!;
    }
}

/// <summary>The checks of the judge next to the checks by hand.</summary>
internal sealed record CalibrationScore(EvalQuestion Question, IReadOnlyList<bool> Expected, Verdict Verdict)
{
    public Grade ExpectedGrade => Verdict.ToGrade(Expected);

    /// <summary>The points on which the judge and the person disagree.</summary>
    public IReadOnlyList<string> Differences =>
        [.. Question.ExpectedPoints.Where((_, index) => Expected[index] != Verdict.Points[index].Present)];
}
