using System.Globalization;
using System.Text.RegularExpressions;

namespace DutchGovRag.Evals;

/// <summary>Splits an answer into sentences, so each claim can be compared with the articles that it cites.</summary>
internal static partial class AnswerSentences
{
    public static IReadOnlyList<string> Split(string answer) => SentenceEnd().Split(answer.Trim());

    /// <summary>Gets the numbers of the sources of a sentence, such as 1 and 3 for "[1, 3]"; empty when it cites nothing.</summary>
    public static IReadOnlyList<int> CitedNumbers(string sentence) =>
        [.. Reference().Matches(sentence)
            .SelectMany(match => Number().Matches(match.Value))
            .Select(number => int.Parse(number.Value, CultureInfo.InvariantCulture))
            .Distinct()
            .Order()];

    /// <summary>A sentence ends before a capital. Its citation can stand before or after the full stop.</summary>
    [GeneratedRegex(@"(?<=[.!?](?:\s*\[[0-9,\s]+\])?)\s+(?=\p{Lu})")]
    private static partial Regex SentenceEnd();

    [GeneratedRegex(@"\[[0-9,\s]+\]")]
    private static partial Regex Reference();

    [GeneratedRegex("[0-9]+")]
    private static partial Regex Number();
}
