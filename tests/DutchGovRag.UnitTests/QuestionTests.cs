using AwesomeAssertions;
using DutchGovRag.Domain.Questions;

namespace DutchGovRag.UnitTests;

public class QuestionTests
{
    [Test]
    [Arguments(1)]
    [Arguments(Question.MaxLength)]
    public void Create_GivenAllowedLength_ShouldKeepTheText(int length)
    {
        var text = new string('a', length);

        new Question(text).Value.Should().Be(text);
    }

    [Test]
    [Arguments(null)]
    [Arguments("")]
    [Arguments(" \n")]
    public void Create_GivenNoText_ShouldThrow(string? text)
    {
        Question.IsValid(text).Should().BeFalse();
        FluentActions.Invoking(() => new Question(text!)).Should().Throw<ArgumentException>();
    }

    [Test]
    public void ToString_GivenQuestion_ShouldNotShowTheText() =>
        new Question("geheim").ToString().Should().Be("Question of 6 characters");

    [Test]
    public void Create_GivenTooLongText_ShouldThrowWithoutRepeatingTheText()
    {
        var text = string.Concat(Enumerable.Repeat("geheim", 200));

        FluentActions.Invoking(() => new Question(text)).Should().Throw<ArgumentException>().Which.Message.Should().NotContain("geheim");
    }
}
