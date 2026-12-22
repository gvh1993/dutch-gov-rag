using AwesomeAssertions;
using DutchGovRag.Domain.Legislation;

namespace DutchGovRag.UnitTests.Ingestion;

public class BwbIdTests
{
    [Test]
    public void Create_GivenBwbId_ShouldKeepValue() =>
        new BwbId("BWBR0005537").Value.Should().Be("BWBR0005537");

    [Test]
    [Arguments("")]
    [Arguments("0005537")]
    [Arguments("BWBR0005537/../x")]
    [Arguments("BWBR0005537\n")]
    public void Create_GivenOtherText_ShouldThrow(string value)
    {
        var create = () => new BwbId(value);

        create.Should().Throw<ArgumentException>();
    }
}
