using AwesomeAssertions;
using DutchGovRag.Evals;

namespace DutchGovRag.UnitTests.Evals;

public class SourceJudgeTests
{
    private static readonly Dictionary<int, string> Sources = new() { [1] = "Text of A.", [3] = "Text of B." };

    [Test]
    [Arguments("Binnen 4 weken [1]. Dat kan later [2, 3].", new[] { "Binnen 4 weken [1].", "Dat kan later [2, 3]." })]
    [Arguments("Binnen 4 weken. [1] Dat kan later. [3]", new[] { "Binnen 4 weken. [1]", "Dat kan later. [3]" })]
    [Arguments("Zie art. 6:20, eerste lid [1].", new[] { "Zie art. 6:20, eerste lid [1]." })]
    public void Split_GivenCitations_ShouldKeepThemWithTheirSentence(string answer, string[] expected) =>
        AnswerSentences.Split(answer).Should().Equal(expected);

    [Test]
    [Arguments("Binnen vier weken [3].", false, true)]
    [Arguments("Ja, dat mag.", true, true)]
    public async Task Judge_ShouldOnlyUseTheCitedSources(string sentence, bool usesFirst, bool usesThird)
    {
        using var chatClient = new StubChatClient("""{"quote":"Text of B.","supported":true}""");

        var checks = await new SourceJudge(chatClient).JudgeAsync("Question?", sentence, Sources, CancellationToken.None);

        checks.Should().Equal(new SentenceCheck(sentence, "Text of B.", true));
        chatClient.Prompt.Contains("[1] Text of A.", StringComparison.Ordinal).Should().Be(usesFirst);
        chatClient.Prompt.Contains("[3] Text of B.", StringComparison.Ordinal).Should().Be(usesThird);
    }

    [Test]
    public async Task Judge_GivenNoDecision_ShouldFail()
    {
        using var chatClient = new StubChatClient("""{"quote":"Text of A."}""");

        var judge = () => new SourceJudge(chatClient).JudgeAsync("Question?", "Ja [1].", Sources, CancellationToken.None);

        await judge.Should().ThrowAsync<InvalidDataException>();
    }

    [Test]
    public void Calibration_ShouldContainEverySentenceOfItsAnswer() =>
        SourceCalibration.Load().Should().OnlyContain(answer => AnswerSentences.Split(answer.Answer)
            .SequenceEqual(answer.Sentences.Where(sentence => !sentence.MadeUp).Select(sentence => sentence.Text)));
}
