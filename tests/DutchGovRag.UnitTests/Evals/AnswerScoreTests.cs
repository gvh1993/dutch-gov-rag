using AwesomeAssertions;
using DutchGovRag.Evals;

namespace DutchGovRag.UnitTests.Evals;

public class AnswerScoreTests
{
    private static readonly EvalQuestion Answerable = new("id", "Question?", ["Core.", "Detail."], ["A", "B"]);
    private static readonly EvalQuestion Unanswerable = new("id", "Question?", [], []);
    private static readonly AssistantAnswer Found = new(true, "Reply. [1]", [new(1, "A"), new(2, "X")]);
    private static readonly AssistantAnswer NotFound = new(false, "Dat weet ik niet.", []);

    [Test]
    [Arguments(new[] { true, true }, "Correct")]
    [Arguments(new[] { true, false }, "Partial")]
    [Arguments(new[] { false, true }, "Wrong")]
    [Arguments(new[] { false, false }, "Wrong")]
    public void Grade_GivenVerdict_ShouldFollowFromThePoints(bool[] present, string expected)
    {
        var verdict = new Verdict([.. present.Select(isPresent => new PointCheck("Quote.", isPresent))]);

        AnswerScore.NeedsJudge(Answerable, Found).Should().BeTrue();
        new AnswerScore(Answerable, Found, verdict).Grade.ToString().Should().Be(expected);
    }

    [Test]
    public void Grade_GivenNoAnswer_ShouldOnlyBeCorrectWhenThereIsNone()
    {
        AnswerScore.NeedsJudge(Answerable, NotFound).Should().BeFalse();
        AnswerScore.NeedsJudge(Unanswerable, NotFound).Should().BeFalse();
        AnswerScore.NeedsJudge(Unanswerable, Found).Should().BeFalse();

        new AnswerScore(Answerable, NotFound, Verdict: null).Grade.Should().Be(Grade.Wrong);
        new AnswerScore(Unanswerable, NotFound, Verdict: null).Grade.Should().Be(Grade.Correct);
        new AnswerScore(Unanswerable, Found, Verdict: null).Grade.Should().Be(Grade.Wrong);
    }

    [Test]
    public void IsSupported_GivenOneUnsupportedSentence_ShouldBeFalseWhateverTheGrade()
    {
        var complete = new Verdict([new PointCheck("Quote.", true), new PointCheck("Quote.", true)]);
        var supported = new AnswerScore(Answerable, Found, complete) { Sentences = [new("Reply. [1]", "Quote.", true)] };
        var madeUp = supported with { Sentences = [.. supported.Sentences, new("Made up. [1]", "", false)] };

        supported.IsSupported.Should().BeTrue();
        madeUp.IsSupported.Should().BeFalse();
        madeUp.Grade.Should().Be(Grade.Correct);
    }

    [Test]
    public void CitesNeededArticles_ShouldRequireAllOfThem()
    {
        new AnswerScore(Answerable, Found, Verdict: null).CitesNeededArticles.Should().BeFalse();
        new AnswerScore(Answerable, Found with { Sources = [new(1, "B"), new(2, "A")] }, Verdict: null).CitesNeededArticles.Should().BeTrue();
    }

    [Test]
    public void Calibration_ShouldCheckEveryPointOfItsQuestion()
    {
        var questions = EvalSet.Load().Questions.ToDictionary(question => question.Id);

        JudgeCalibration.Load().Should().OnlyHaveUniqueItems(example => example.Id).And
            .OnlyContain(example => example.Present.Count == questions[example.Id].ExpectedPoints.Count);
    }
}
