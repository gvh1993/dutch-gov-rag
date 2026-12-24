using System.Text;
using System.Text.RegularExpressions;

namespace DutchGovRag.Application.Features.Mail;

/// <summary>Finds the words of the language model back in the mail.</summary>
internal static partial class MailQuote
{
    private static readonly char[] Punctuation = [' ', '.', ',', ';', ':', '-', '\'', '"'];

    /// <summary>
    /// Gets the matching piece of the mail, or null when it is not there. Only differences that do not change the
    /// meaning are allowed: capitals, line breaks, how a character is stored or drawn, and punctuation around the quote.
    /// </summary>
    public static string? Find(string quote, params ReadOnlySpan<string> parts)
    {
        var words = Normalize(quote).TrimStart(Punctuation);

        // First with the punctuation at the end, because it can be a part of the name: "Bakker B.V.".
        return FindWords(words.Trim(), parts) ?? FindWords(words.TrimEnd(Punctuation), parts);
    }

    private static string? FindWords(string words, ReadOnlySpan<string> parts)
    {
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

    private static string Normalize(string text)
    {
        // The same letter with an accent can be stored as one character or as two.
        var visible = Invisible().Replace(text.Normalize(NormalizationForm.FormC), "");

        return Dash().Replace(WhiteSpace().Replace(visible, " "), "-")
            .Replace('’', '\'').Replace('‘', '\'').Replace('“', '"').Replace('”', '"');
    }

    /// <summary>For example a soft hyphen or a space without width.</summary>
    [GeneratedRegex(@"\p{Cf}")]
    private static partial Regex Invisible();

    [GeneratedRegex(@"\p{Pd}")]
    private static partial Regex Dash();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
