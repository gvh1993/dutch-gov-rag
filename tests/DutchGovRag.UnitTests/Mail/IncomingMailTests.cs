using AwesomeAssertions;
using DutchGovRag.Domain.Mail;

namespace DutchGovRag.UnitTests.Mail;

public class IncomingMailTests
{
    [Test]
    public void Create_GivenLongestParts_ShouldKeepThem()
    {
        var mail = new IncomingMail(new string('a', IncomingMail.MaxSenderBytes), new string('b', IncomingMail.MaxSubjectBytes), new string('c', IncomingMail.MaxBodyBytes));

        mail.Sender.Should().HaveLength(IncomingMail.MaxSenderBytes);
        mail.Subject.Should().HaveLength(IncomingMail.MaxSubjectBytes);
        mail.Body.Should().HaveLength(IncomingMail.MaxBodyBytes);
    }

    [Test]
    [Arguments(" ", "", "tekst")]
    [Arguments("jan@example.com", "", " \n")]
    [Arguments("jan@example.com", null, "tekst")]
    public void Create_GivenMissingPart_ShouldThrow(string sender, string? subject, string body) =>
        FluentActions.Invoking(() => new IncomingMail(sender, subject!, body)).Should().Throw<ArgumentException>();

    [Test]
    [Arguments(IncomingMail.MaxSenderBytes + 1, 0, 1)]
    [Arguments(1, IncomingMail.MaxSubjectBytes + 1, 1)]
    [Arguments(1, 0, IncomingMail.MaxBodyBytes + 1)]
    public void Create_GivenTooLongPart_ShouldThrowWithoutRepeatingIt(int sender, int subject, int body) =>
        FluentActions.Invoking(() => new IncomingMail(new string('q', sender), new string('q', subject), new string('q', body)))
            .Should().Throw<ArgumentException>().Which.Message.Should().NotContain("qq");

    /// <summary>A limit in characters would let an outsider push the instructions out of the memory of the model.</summary>
    [Test]
    public void IsBody_GivenCharactersOfSeveralBytes_ShouldCountTheBytes() =>
        IncomingMail.IsBody(string.Concat(Enumerable.Repeat("𓂀", (IncomingMail.MaxBodyBytes / 4) + 1))).Should().BeFalse();

    [Test]
    public void ToString_GivenMail_ShouldNotShowTheText() =>
        new IncomingMail("geheim@example.com", "geheim", "geheim").ToString().Should().Be("Mail of 6 characters");
}
