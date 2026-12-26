using System.Text;
using System.Text.RegularExpressions;

namespace DutchGovRag.Domain.Mail;

/// <summary>
/// Words that are really in a mail. Only <see cref="IncomingMail"/> can make one, so a value of this type is never made up.
/// Two quotes are equal when they only differ in capitals.
/// </summary>
public sealed partial class MailQuote : IEquatable<MailQuote>
{
    private static readonly char[] Punctuation = [' ', '.', ',', ';', ':', '-', '\'', '"'];

    private MailQuote(string text) => Text = text;

    public string Text { get; }

    public bool Equals(MailQuote? other) => other is not null && string.Equals(Text, other.Text, StringComparison.OrdinalIgnoreCase);

    public override bool Equals(object? obj) => Equals(obj as MailQuote);

    public override int GetHashCode() => StringComparer.OrdinalIgnoreCase.GetHashCode(Text);

    /// <summary>Not the text, so it does not end up in a log by accident (ADR 8).</summary>
    public override string ToString() => $"Quote of {Text.Length} characters";

    /// <summary>
    /// Gets the matching piece of the mail, or null when it is not there. Only differences that do not change the
    /// meaning are allowed: capitals, line breaks, how a character is stored or drawn, and punctuation around the quote.
    /// </summary>
    internal static MailQuote? Find(string quote, params ReadOnlySpan<string> parts)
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
                return new MailQuote(match.Value);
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
