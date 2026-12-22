using AwesomeAssertions;
using DutchGovRag.Evals;

namespace DutchGovRag.UnitTests.Evals;

public class EvalSetTests
{
    private static readonly EvalSet EvalSet = EvalSet.Load();

    [Test]
    public void Load_ShouldGiveTwentyDifferentQuestions()
    {
        EvalSet.Laws.Should().NotBeEmpty();
        EvalSet.Questions.Should().HaveCount(20);
        EvalSet.Questions.Should().OnlyHaveUniqueItems(question => question.Id);
        EvalSet.Questions.Should().OnlyHaveUniqueItems(question => question.Question);
    }

    [Test]
    public void Load_ShouldGiveArticlesForAnswerableQuestionsOnly() =>
        EvalSet.Questions.Should().OnlyContain(question => question.IsAnswerable == question.Articles.Count > 0);
}
