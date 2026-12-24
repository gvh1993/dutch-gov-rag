using System.Text.RegularExpressions;

namespace DutchGovRag.Application.Features.Mail;

/// <summary>Finds the words of the language model back in the mail.</summary>
internal static partial class MailQuote
{
    /// <summary>
    /// Gets the matching piece of the mail, or null when it is not there. Only differences that do not change the
    /// meaning are allowed: capitals, line breaks, the form of quotation marks, and punctuation around the quote.
    /// </summary>
    public static string? Find(string quote, params ReadOnlySpan<string> parts)
    {
        var words = Normalize(quote).Trim(' ', '.', ',', ';', ':', '-', '\'', '"');
        if (words.Length == 0)
        {
            return null;
        }

        foreach (var part in parts)
        {
            // Only whole words: "Jan" is not the applicant because the mail says "januari".
            var match = Regex.Match(
                Normalize(part), $@"(?<!\w){Regex.Escape(words)}(?!\w)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
            if (match.Success)
            {
                return match.Value;
            }
        }

        return null;
    }

    private static string Normalize(string text) =>
        WhiteSpace().Replace(text, " ").Replace('’', '\'').Replace('‘', '\'').Replace('“', '"').Replace('”', '"');

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
