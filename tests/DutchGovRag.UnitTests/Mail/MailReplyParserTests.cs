using System.Text.Json;
using AwesomeAssertions;
using DutchGovRag.Application.Features.Mail;
using DutchGovRag.Domain.Mail;

namespace DutchGovRag.UnitTests.Mail;

public class MailReplyParserTests
{
    private static readonly IncomingMail Mail = new(
        "Eva Smit <eva@example.com>",
        "Verzoek over de zwembaden",
        "Graag ontvang ik de energierekeningen en de onderhoudsplannen over heel 2023.");

    [Test]
    public void Parse_GivenWordsOfTheMail_ShouldProposeThem()
    {
        var proposal = Parse(applicant: "Eva Smit", requested: ["de energierekeningen", "de onderhoudsplannen"], period: "heel 2023");

        proposal.Should().BeEquivalentTo(new MailProposal(MailKind.WooRequest)
        {
            Applicant = "Eva Smit",
            RequestedInformation = ["de energierekeningen", "de onderhoudsplannen"],
            Period = "heel 2023",
        });
    }

    [Test]
    public void Parse_GivenInventedValues_ShouldLeaveThemOutAndReportThem()
    {
        var proposal = Parse(applicant: "Eva de Smit", requested: ["de energierekeningen", "de personeelsdossiers"], period: "2024")!;

        proposal.Applicant.Should().BeNull();
        proposal.RequestedInformation.Should().Equal("de energierekeningen");
        proposal.Period.Should().BeNull();
        proposal.Problems.Should().Equal(
            new MailProblem(MailField.Applicant, MailProblemReason.NotInMail),
            new MailProblem(MailField.RequestedInformation, MailProblemReason.NotInMail),
            new MailProblem(MailField.Period, MailProblemReason.NotInMail));
    }

    [Test]
    public void Parse_GivenEmptyValues_ShouldOnlyReportWhatARequestNeeds()
    {
        var proposal = Parse(applicant: "", requested: [" "], period: "")!;

        proposal.Problems.Should().Equal(
            new MailProblem(MailField.Applicant, MailProblemReason.Missing),
            new MailProblem(MailField.RequestedInformation, MailProblemReason.Missing));
    }

    [Test]
    public void Parse_GivenSameItemTwice_ShouldKeepItOnce() =>
        Parse(applicant: "Eva Smit", requested: ["de energierekeningen", "De energierekeningen."], period: "")!
            .RequestedInformation.Should().Equal("de energierekeningen");

    [Test]
    public void Parse_GivenMoreItemsThanAllowed_ShouldReportThatSomeAreMissing()
    {
        var items = Enumerable.Range(1, MailPrompt.MaxRequestedItems + 1).Select(number => $"rapport {number}").ToArray();
        var mail = new IncomingMail("Eva Smit", "", string.Join(", ", items));

        var proposal = Parse(applicant: "Eva Smit", requested: items, period: "", mail: mail)!;

        proposal.RequestedInformation.Should().Equal(items[..MailPrompt.MaxRequestedItems]);
        proposal.Problems.Should().Equal(new MailProblem(MailField.RequestedInformation, MailProblemReason.TooMany));
    }

    [Test]
    public void Parse_GivenRepeatedItems_ShouldNotDropAnotherOneForThem()
    {
        string[] items = [.. Enumerable.Repeat("de energierekeningen", MailPrompt.MaxRequestedItems), "de onderhoudsplannen"];

        Parse(applicant: "Eva Smit", requested: items, period: "")!
            .RequestedInformation.Should().Equal("de energierekeningen", "de onderhoudsplannen");
    }

    [Test]
    public void Parse_GivenApplicantInTheSubject_ShouldFindIt() =>
        Parse(applicant: "Jan Jansen", requested: ["het advies"], period: "", mail: new IncomingMail("info@example.com", "Verzoek van Jan Jansen", "Graag het advies"))!
            .Applicant.Should().Be("Jan Jansen");

    [Test]
    public void ToString_GivenProposal_ShouldNotShowPersonalData()
    {
        var proposal = Parse(applicant: "Eva Smit", requested: ["de energierekeningen"], period: "heel 2023")!;

        new ReadMailResult.Read(proposal).ToString().Should().NotContain("Eva").And.NotContain("2023");
    }

    [Test]
    public void Parse_GivenAnotherKind_ShouldNotProposeARequest() =>
        Parse(applicant: "Eva Smit", requested: ["de energierekeningen"], period: "heel 2023", kind: "anders")
            .Should().BeEquivalentTo(new MailProposal(MailKind.Other));

    [Test]
    [Arguments("")]
    [Arguments("null")]
    [Arguments("Dit is een Woo-verzoek.")]
    [Arguments("""{ "applicant": "Eva Smit", "requestedInformation": ["de ener""")]
    [Arguments("""{ "applicant": "Eva Smit", "period": "", "kind": "woo-verzoek" }""")]
    public void Parse_GivenReplyInAnotherForm_ShouldReturnNull(string reply) =>
        MailReplyParser.Parse(reply, Mail).Should().BeNull();

    private static MailProposal? Parse(string applicant, string[] requested, string period, string kind = "woo-verzoek", IncomingMail? mail = null) =>
        MailReplyParser.Parse(JsonSerializer.Serialize(new { applicant, requestedInformation = requested, period, kind }), mail ?? Mail);
}
