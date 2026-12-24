using AwesomeAssertions;
using DutchGovRag.Domain.Mail;

namespace DutchGovRag.UnitTests.Mail;

public class IncomingMailTests
{
    [Test]
    public void Create_GivenLongestParts_ShouldKeepThem()
    {
        var mail = new IncomingMail(new string('a', IncomingMail.MaxSenderLength), new string('b', IncomingMail.MaxSubjectLength), new string('c', IncomingMail.MaxBodyLength));

        mail.Sender.Should().HaveLength(IncomingMail.MaxSenderLength);
        mail.Subject.Should().HaveLength(IncomingMail.MaxSubjectLength);
        mail.Body.Should().HaveLength(IncomingMail.MaxBodyLength);
    }

    [Test]
    [Arguments(" ", "", "tekst")]
    [Arguments("jan@example.com", "", " \n")]
    [Arguments("jan@example.com", null, "tekst")]
    public void Create_GivenMissingPart_ShouldThrow(string sender, string? subject, string body) =>
        FluentActions.Invoking(() => new IncomingMail(sender, subject!, body)).Should().Throw<ArgumentException>();

    [Test]
    [Arguments(IncomingMail.MaxSenderLength + 1, 0, 1)]
    [Arguments(1, IncomingMail.MaxSubjectLength + 1, 1)]
    [Arguments(1, 0, IncomingMail.MaxBodyLength + 1)]
    public void Create_GivenTooLongPart_ShouldThrowWithoutRepeatingIt(int sender, int subject, int body) =>
        FluentActions.Invoking(() => new IncomingMail(new string('q', sender), new string('q', subject), new string('q', body)))
            .Should().Throw<ArgumentException>().Which.Message.Should().NotContain("qq");

    [Test]
    public void ToString_GivenMail_ShouldNotShowTheText() =>
        new IncomingMail("geheim@example.com", "geheim", "geheim").ToString().Should().Be("Mail of 6 characters");
}
