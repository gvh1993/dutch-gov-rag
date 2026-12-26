using AwesomeAssertions;
using DutchGovRag.Application.Features.Import;

namespace DutchGovRag.UnitTests.Import;

public class QuestionWriterTests
{
    [Test]
    [Arguments("Mag dat?\nHoe lang duurt het?", new[] { "Mag dat?", "Hoe lang duurt het?" })]
    [Arguments("Hier zijn drie vragen:\n1. Mag dat?\n- Mag dat?\n* Kan het later?", new[] { "Mag dat?", "Kan het later?" })]
    [Arguments("Een?\nTwee?\nDrie?\nVier?", new[] { "Een?", "Twee?", "Drie?" })]
    [Arguments("Dit artikel gaat over termijnen.", new string[0])]
    public void Parse_ShouldOnlyKeepDifferentQuestions(string reply, string[] expected) =>
        QuestionWriter.Parse(reply).Should().Equal(expected);
}
