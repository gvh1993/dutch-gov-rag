using AwesomeAssertions;
using DutchGovRag.Domain.Mail;
using DutchGovRag.Domain.WooRequests;

namespace DutchGovRag.UnitTests.WooRequests;

public class WooRequestProposalTests
{
    private static readonly IncomingMail Mail = new(
        "Eva Smit <eva@example.com>",
        "Verzoek over de zwembaden",
        "Graag ontvang ik de energierekeningen en de onderhoudsplannen over heel 2023.");

    [Test]
    public void Create_GivenWordsOfTheMail_ShouldProposeThem()
    {
        var proposal = WooRequestProposal.Create(Mail, "Eva Smit", ["de energierekeningen", "de onderhoudsplannen"], "heel 2023");

        proposal.Applicant!.Text.Should().Be("Eva Smit");
        Texts(proposal).Should().Equal("de energierekeningen", "de onderhoudsplannen");
        proposal.Period!.Text.Should().Be("heel 2023");
        proposal.Problems.Should().BeEmpty();
    }

    [Test]
    public void Create_GivenInventedValues_ShouldLeaveThemOutAndReportThem()
    {
        var proposal = WooRequestProposal.Create(Mail, "Eva de Smit", ["de energierekeningen", "de personeelsdossiers"], "2024");

        proposal.Applicant.Should().BeNull();
        Texts(proposal).Should().Equal("de energierekeningen");
        proposal.Period.Should().BeNull();
        proposal.Problems.Should().Equal(
            new ProposalProblem(ProposalField.Applicant, ProblemReason.NotInMail),
            new ProposalProblem(ProposalField.RequestedInformation, ProblemReason.NotInMail),
            new ProposalProblem(ProposalField.Period, ProblemReason.NotInMail));
    }

    [Test]
    public void Create_GivenEmptyValues_ShouldOnlyReportWhatARequestNeeds() =>
        WooRequestProposal.Create(Mail, "", [" "], "").Problems.Should().Equal(
            new ProposalProblem(ProposalField.Applicant, ProblemReason.Missing),
            new ProposalProblem(ProposalField.RequestedInformation, ProblemReason.Missing));

    [Test]
    public void Create_GivenSameItemTwice_ShouldKeepItOnce() =>
        Texts(WooRequestProposal.Create(
                new IncomingMail("Eva Smit", "De offerte", "Graag de offerte."), "Eva Smit", ["De offerte", "de offerte."], ""))
            .Should().Equal("De offerte");

    [Test]
    public void Create_GivenMoreItemsThanAllowed_ShouldReportThatThereCanBeMore()
    {
        var items = Enumerable.Range(1, WooRequestProposal.MaxRequestedItems + 1).Select(number => $"rapport {number}").ToArray();

        var proposal = WooRequestProposal.Create(new IncomingMail("Eva Smit", "", string.Join(", ", items)), "Eva Smit", items, "");

        Texts(proposal).Should().Equal(items[..WooRequestProposal.MaxRequestedItems]);
        proposal.Problems.Should().Equal(new ProposalProblem(ProposalField.RequestedInformation, ProblemReason.TooMany));
    }

    [Test]
    public void Create_GivenRepeatedItems_ShouldNotDropAnotherOneForThem()
    {
        string[] items = [.. Enumerable.Repeat("de energierekeningen", WooRequestProposal.MaxRequestedItems), "de onderhoudsplannen"];

        Texts(WooRequestProposal.Create(Mail, "Eva Smit", items, "")).Should().Equal("de energierekeningen", "de onderhoudsplannen");
    }

    [Test]
    public void Create_GivenApplicantInTheSubject_ShouldFindIt() =>
        WooRequestProposal.Create(new IncomingMail("info@example.com", "Verzoek van Jan Jansen", "Graag het advies"), "Jan Jansen", ["het advies"], "")
            .Applicant!.Text.Should().Be("Jan Jansen");

    [Test]
    public void ToString_GivenProposal_ShouldNotShowPersonalData() =>
        WooRequestProposal.Create(Mail, "Eva Smit", ["de energierekeningen"], "heel 2023").ToString().Should().Be("Proposal with 1 requested items");

    private static IEnumerable<string> Texts(WooRequestProposal proposal) => proposal.RequestedInformation.Select(quote => quote.Text);
}
