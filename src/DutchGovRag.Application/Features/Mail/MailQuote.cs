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
        var words = Normalize(quote).Trim(Punctuation);
        if (words.Length == 0)
        {
            return null;
        }

        // Only whole words: "Jan" is not the applicant because the mail says "januari". A dot after a single capital is a
        // part of the name, as in "Bakker B.V.".
        var pattern = $@"(?<!\w){Regex.Escape(words)}(?!\w)((?-i:(?<=\b\p{{Lu}}))\.)?";
        foreach (var part in parts)
        {
            var match = Regex.Match(Normalize(part), pattern, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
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
        var visible = Invisible().Replace(Invalid().Replace(text, "").Normalize(NormalizationForm.FormC), "");

        return Dash().Replace(WhiteSpace().Replace(visible, " "), "-")
            .Replace('’', '\'').Replace('‘', '\'').Replace('“', '"').Replace('”', '"');
    }

    /// <summary>What is not a character in Unicode: U+FFFE, U+FFFF and half of a pair. Normalize does not accept these.</summary>
    [GeneratedRegex(@"[\uFFFE\uFFFF]|[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]")]
    private static partial Regex Invalid();

    /// <summary>For example a soft hyphen or a space without width.</summary>
    [GeneratedRegex(@"\p{Cf}")]
    private static partial Regex Invisible();

    [GeneratedRegex(@"\p{Pd}")]
    private static partial Regex Dash();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
