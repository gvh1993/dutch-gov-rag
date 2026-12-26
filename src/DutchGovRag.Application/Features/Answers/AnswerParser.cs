using System.Globalization;
using System.Text.RegularExpressions;
using DutchGovRag.Application.Features.Import;

namespace DutchGovRag.Application.Features.Answers;

/// <summary>
/// Checks the reply of the language model. The prompt asks for citations, but a model does not always listen, so only
/// a reply that cites existing sources becomes an answer. This does not prove that the source supports the claim.
/// </summary>
internal static partial class AnswerParser
{
    /// <summary>Gets the answer, or null when the model did not know it or did not cite properly.</summary>
    public static Answer? Parse(string reply, IReadOnlyList<DocumentChunk> sources)
    {
        // Only in capitals, as the prompt asks: "onbekend" is also a normal word in an answer.
        if (reply.Contains(AnswerPrompt.Unknown, StringComparison.Ordinal))
        {
            return null;
        }

        var numbers = Reference().Matches(reply)
            .SelectMany(match => match.Groups["number"].Captures)
            .Select(capture => int.TryParse(capture.Value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : 0)
            .Distinct()
            .Order()
            .ToList();

        // A number that does not exist means that the model made something up.
        return numbers.Count == 0 || numbers.Exists(number => number < 1 || number > sources.Count)
            ? null
            : new Answer(
                reply.Trim(),
                [.. numbers.Select(number => new AnswerSource(number, sources[number - 1].Citation, sources[number - 1].Source))]);
    }

    [GeneratedRegex(Answer.ReferencePattern)]
    private static partial Regex Reference();
}
