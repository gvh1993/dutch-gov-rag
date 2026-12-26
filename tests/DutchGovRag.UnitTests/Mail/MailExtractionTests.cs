using AwesomeAssertions;
using DutchGovRag.Application.Features.Mail;

namespace DutchGovRag.UnitTests.Mail;

public class MailExtractionTests
{
    [Test]
    public void Parse_GivenCompleteReply_ShouldReadEveryField()
    {
        var extraction = MailExtraction.Parse(
            """{ "applicant": "Eva Smit", "requestedInformation": ["de offerte"], "period": "heel 2023", "kind": "anders" }""")!;

        extraction.Applicant.Should().Be("Eva Smit");
        extraction.RequestedInformation.Should().Equal("de offerte");
        extraction.Period.Should().Be("heel 2023");
        extraction.Kind.Should().Be("anders");
        extraction.ToString().Should().NotContain("Eva");
    }

    [Test]
    [Arguments("")]
    [Arguments("null")]
    [Arguments("Dit is een Woo-verzoek.")]
    [Arguments("""{ "applicant": "Eva Smit", "requestedInformation": ["de ener""")]
    [Arguments("""{ "applicant": "Eva Smit", "period": "", "kind": "woo-verzoek" }""")]
    [Arguments("""{ "applicant": null, "requestedInformation": [], "period": "", "kind": "woo-verzoek" }""")]
    public void Parse_GivenReplyInAnotherForm_ShouldReturnNull(string reply) =>
        MailExtraction.Parse(reply).Should().BeNull();
}
