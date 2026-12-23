using AwesomeAssertions;
using DutchGovRag.Domain.Documents;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.UnitTests.Import;

public class DocumentIdTests
{
    [Test]
    [Arguments("werkinstructie-bezwaar", true)]
    [Arguments("regeling-2026", true)]
    [Arguments("", false)]
    [Arguments("Regeling", false)]
    [Arguments("regeling--2026", false)]
    [Arguments("regeling\n", false)]
    [Arguments("../regeling", false)]
    public void IsValid_GivenValue_ShouldOnlyAcceptTheFormat(string value, bool expected) =>
        DocumentId.IsValid(value).Should().Be(expected);

    [Test]
    public void IsValid_GivenIdOfLaw_ShouldRefuseIt()
    {
        const string Law = "BWBR0005537";

        BwbId.IsValid(Law).Should().BeTrue();
        DocumentId.IsValid(Law).Should().BeFalse("a document must not be able to replace a law");
    }
}
