using AwesomeAssertions;
using DutchGovRag.Evals;

namespace DutchGovRag.UnitTests.Evals;

public class RetrievalScoreTests
{
    [Test]
    [Arguments(new[] { "A" }, new[] { "A", "X" }, true, 1.0)]
    [Arguments(new[] { "A" }, new[] { "X", "A", "A" }, true, 0.5)]
    [Arguments(new[] { "A" }, new[] { "X", "X", "X", "X", "A" }, true, 0.2)]
    [Arguments(new[] { "A" }, new[] { "X", "X", "X", "X", "X", "X", "X", "A" }, false, 0.125)]
    [Arguments(new[] { "A" }, new[] { "X", "Y" }, false, 0.0)]
    [Arguments(new[] { "A", "B" }, new[] { "X", "B", "X", "A" }, true, 0.5)]
    [Arguments(new[] { "A", "B" }, new[] { "A", "X" }, false, 1.0)]
    public void Create_ShouldScoreThePositionOfTheNeededArticles(
        string[] needed, string[] found, bool isComplete, double reciprocalRank)
    {
        var score = RetrievalScore.Create(new EvalQuestion("id", "Question?", ["Point."], needed), sourceCount: 5, found);

        score.IsComplete.Should().Be(isComplete);
        score.ReciprocalRank.Should().Be(reciprocalRank);
    }

    [Test]
    [Arguments(5, false)]
    [Arguments(6, true)]
    public void Create_GivenTheSourceCountOfTheAssistant_ShouldOnlyCountArticlesThatTheModelGets(int sourceCount, bool isComplete)
    {
        var score = RetrievalScore.Create(new EvalQuestion("id", "Question?", ["Point."], ["A"]), sourceCount, ["X", "X", "X", "X", "X", "A"]);

        score.IsComplete.Should().Be(isComplete);
    }
}
