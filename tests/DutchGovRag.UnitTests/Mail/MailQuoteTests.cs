using AwesomeAssertions;
using DutchGovRag.Domain.Mail;

namespace DutchGovRag.UnitTests.Mail;

public class MailQuoteTests
{
    [Test]
    [Arguments("het advies", "Ik wil Het advies.", "Het advies")]
    [Arguments("de brief van de wethouder", "Graag de brief\r\n   van de wethouder.", "de brief van de wethouder")]
    [Arguments("foto's", "Stuur mij foto’s.", "foto's")]
    [Arguments("- \"het advies\".", "Ik wil het advies ontvangen", "het advies")]
    [Arguments("Bakker B.V.", "Ik vraag dit namens Bakker B.V. in Ede", "Bakker B.V.")]
    [Arguments("Jansen, J", "Van: \"Jansen, J.\"", "Jansen, J.")]
    [Arguments("het advies.", "Ik wil het advies.", "het advies")]
    [Arguments("Eva Smit,", "Groet, Eva Smit, Ede", "Eva Smit")]
    [Arguments("\"het advies\"", "Stuur \"het advies\" toe", "het advies")]
    [Arguments("2023-2024", "Over 2023–2024 graag", "2023-2024")]
    [Arguments("Jos\u00e9", "Groet, Jose\u0301", "Jos\u00e9")]
    [Arguments("onderhoud", "Het onder\u00adhoud", "onderhoud")]
    [Arguments("prijs (excl. btw)", "De prijs (excl. btw) graag", "prijs (excl. btw)")]
    public void Find_GivenOnlyDifferencesInForm_ShouldReturnTheWordsOfTheMail(string quote, string mail, string expected) =>
        Find(quote, mail).Should().Be(expected);

    [Test]
    [Arguments("het adviesrapport", "Ik wil het advies.")]
    [Arguments("het advies van 2024", "Ik wil het advies van 2023.")]
    [Arguments("Jan", "In januari vroeg ik dit al.")]
    [Arguments("an", "Jan")]
    [Arguments(".*", "Ik wil het advies.")]
    [Arguments(" . ", "Ik wil het advies.")]
    [Arguments("", "Ik wil het advies.")]
    public void Find_GivenWordsThatAreNotInTheMail_ShouldReturnNull(string quote, string mail) =>
        Find(quote, mail).Should().BeNull();

    /// <summary>An outsider chooses these, and must not be able to make the mail unreadable. Not as arguments: a test name cannot hold them.</summary>
    [Test]
    public void Find_GivenInvalidCharactersInTheMail_ShouldIgnoreThem() =>
        Find("het advies", "\uFFFE Graag het\uD800 ad\uFFFFvies \uDC00 𓂀").Should().Be("het advies");

    [Test]
    public void Find_GivenWordsSpreadOverTwoParts_ShouldReturnNull() =>
        new IncomingMail("eva@example.com", "Vraag over het", "advies graag").FindQuote("het advies").Should().BeNull();

    [Test]
    public void ToString_GivenQuote_ShouldNotShowTheText() =>
        new IncomingMail("eva@example.com", "", "geheim").FindQuote("geheim")!.ToString().Should().Be("Quote of 6 characters");

    private static string? Find(string words, string body) => new IncomingMail("eva@example.com", "", body).FindQuote(words)?.Text;
}
