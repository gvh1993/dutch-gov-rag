using System.Text.Json;

namespace DutchGovRag.Evals;

/// <summary>
/// An answer of the assistant whose sentences were compared with the law by hand, from <c>source-calibration.json</c>.
/// Shows how often <see cref="SourceJudge"/> can be trusted.
/// </summary>
/// <param name="Id">The question that was answered.</param>
/// <param name="Answer">The answer of the assistant, unchanged.</param>
/// <param name="Sources">The text of the cited articles, by their number in the answer.</param>
/// <param name="Sentences">Every sentence of the answer. For some answers also a made-up sentence.</param>
internal sealed record SourceCalibration(
    string Id, string Answer, IReadOnlyDictionary<int, string> Sources, IReadOnlyList<SourceExample> Sentences)
{
    public static IReadOnlyList<SourceCalibration> Load()
    {
        using var stream = typeof(SourceCalibration).Assembly.GetManifestResourceStream("source-calibration.json")!;

        return JsonSerializer.Deserialize<IReadOnlyList<SourceCalibration>>(stream, JsonSerializerOptions.Web)!;
    }
}

/// <param name="Text">The sentence, with its citation.</param>
/// <param name="Supported">Whether the cited articles support it, checked by hand.</param>
/// <param name="MadeUp">True when we wrote the sentence ourselves, with an error that the judge must find.</param>
internal sealed record SourceExample(string Text, bool Supported, bool MadeUp = false);

/// <summary>The check of the judge next to the check by hand.</summary>
internal sealed record SourceCalibrationScore(EvalQuestion Question, SourceExample Example, SentenceCheck Check)
{
    public bool Agrees => Example.Supported == Check.Supported;
}
