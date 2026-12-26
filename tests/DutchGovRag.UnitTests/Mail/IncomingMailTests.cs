using AwesomeAssertions;
using DutchGovRag.Domain.Mail;

namespace DutchGovRag.UnitTests.Mail;

public class IncomingMailTests
{
    [Test]
    [Arguments(" ", "", "tekst")]
    [Arguments("jan@example.com", "", " \n")]
    [Arguments("jan@example.com", null, "tekst")]
    public void Create_GivenMissingPart_ShouldThrowWithoutRepeatingTheRest(string sender, string? subject, string body) =>
        FluentActions.Invoking(() => new IncomingMail(sender, subject!, body))
            .Should().Throw<ArgumentException>().Which.Message.Should().NotContain("tekst").And.NotContain("jan@");

    [Test]
    public void ToString_GivenMail_ShouldNotShowTheText() =>
        new IncomingMail("geheim@example.com", "geheim", "geheim").ToString().Should().Be("Mail of 6 characters");

    /// <summary>The address of the sender is not something that the sender asks for.</summary>
    [Test]
    public void Find_GivenWordsOfTheSender_ShouldOnlyFindThemAsAName()
    {
        var mail = new IncomingMail("Eva Smit <eva@example.com>", "", "Graag het advies.");

        mail.FindName("Eva Smit")!.Text.Should().Be("Eva Smit");
        mail.FindQuote("Eva Smit").Should().BeNull();
    }
}
