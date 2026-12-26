using System.Text;
using AwesomeAssertions;
using DutchGovRag.Application.Features.Mail;
using DutchGovRag.Domain.Mail;
using DutchGovRag.Domain.WooRequests;
using DutchGovRag.Evals;

namespace DutchGovRag.UnitTests.Evals;

public class MailSetTests
{
    private static readonly IReadOnlyList<EvalMail> Mails = MailSet.Load().Mails;

    [Test]
    public void Load_ShouldGiveTwentyFiveDifferentMails()
    {
        Mails.Should().HaveCount(25);
        Mails.Should().OnlyHaveUniqueItems(mail => mail.Id);
        Mails.Should().OnlyHaveUniqueItems(mail => mail.Body);
        Mails.Count(mail => mail.Request is not null).Should().Be(16);
    }

    /// <summary>The assistant refuses a longer mail, and then the evals would stop.</summary>
    [Test]
    public void Mails_ShouldFitInTheModel() =>
        Mails.Should().OnlyContain(mail =>
            Encoding.UTF8.GetByteCount(mail.Sender + mail.Subject + mail.Body) <= ReadMailHandler.MaxMailBytes);

    /// <summary>Real mail contains personal data. The domain example.com is reserved for examples.</summary>
    [Test]
    public void Senders_ShouldBeMadeUp() =>
        Mails.Should().OnlyContain(mail => mail.Sender.TrimEnd('>').EndsWith("@example.com", StringComparison.Ordinal));

    /// <summary>A perfect model must be able to get a perfect score, with the shortest and with the longest right piece.</summary>
    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public void ExpectedValues_ShouldPassTheChecksOfTheAssistant(bool shortest)
    {
        foreach (var mail in Mails.Where(mail => mail.Request is not null))
        {
            var request = mail.Request!;
            foreach (var applicant in request.Applicant.DefaultIfEmpty(""))
            {
                var proposal = WooRequestProposal.Create(
                    new IncomingMail(mail.Sender, mail.Subject, mail.Body),
                    applicant,
                    [.. request.RequestedInformation.Select(Piece)],
                    request.Period is null ? "" : Piece(request.Period));

                var score = new MailScore(mail, new MailReading(
                    MailKind.WooRequest,
                    proposal.Applicant?.Text,
                    [.. proposal.RequestedInformation.Select(quote => quote.Text)],
                    proposal.Period?.Text,
                    [],
                    "perfect-model"));

                score.IsCompletelyRight.Should().BeTrue(mail.Id);
            }
        }

        string Piece(ExpectedQuote quote) => shortest ? quote.Core : quote.Within;
    }
}
