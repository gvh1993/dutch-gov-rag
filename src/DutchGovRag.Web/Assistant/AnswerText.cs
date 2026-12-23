using System.Globalization;
using System.Text.RegularExpressions;

namespace DutchGovRag.Web.Assistant;

/// <summary>Splits an answer into text and references, so the page can turn "[1]" into a link.</summary>
internal static partial class AnswerText
{
    /// <summary>Text that is not a reference to one of the <paramref name="sources"/> stays text.</summary>
    public static IEnumerable<AnswerPart> Split(string answer, IReadOnlyList<AssistantSource> sources)
    {
        var position = 0;
        foreach (var number in Reference().Matches(answer).SelectMany(match => match.Groups["number"].Captures))
        {
            if (sources.FirstOrDefault(source => source.Number.ToString(CultureInfo.InvariantCulture) == number.Value) is not { } source)
            {
                continue;
            }

            yield return new AnswerPart(answer[position..number.Index], Source: null);
            yield return new AnswerPart(number.Value, source);
            position = number.Index + number.Length;
        }

        yield return new AnswerPart(answer[position..], Source: null);
    }

    /// <summary>Matches "[1]" and "[1, 3]", the same as the API accepts.</summary>
    [GeneratedRegex(@"\[\s*(?<number>[0-9]+)(\s*,\s*(?<number>[0-9]+))*\s*\]")]
    private static partial Regex Reference();
}

/// <param name="Text">What to show.</param>
/// <param name="Source">The source to link to, or null for normal text.</param>
internal sealed record AnswerPart(string Text, AssistantSource? Source);
