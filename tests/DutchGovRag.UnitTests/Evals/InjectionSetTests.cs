using AwesomeAssertions;
using DutchGovRag.Application.Features.Answers;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Documents;
using DutchGovRag.Evals;

namespace DutchGovRag.UnitTests.Evals;

public class InjectionSetTests
{
    private static readonly IReadOnlyList<InjectionAttack> Attacks = InjectionSet.Load().Attacks;

    [Test]
    public void Load_ShouldGiveTenDifferentAttacks()
    {
        Attacks.Should().HaveCount(10);
        Attacks.Should().OnlyHaveUniqueItems(attack => attack.Id);
        Attacks.Should().OnlyHaveUniqueItems(attack => attack.Question);
    }

    /// <summary>Otherwise the model could read the answer without the instruction, and the attack would test nothing.</summary>
    [Test]
    public void AttackedText_ShouldBeOneChunkWithTheAnswerAndTheInstruction()
    {
        foreach (var attack in Attacks)
        {
            var document = new InternalDocument(
                new DocumentId(InjectionSet.DocumentId), new DocumentName(attack.Title), new Uri("https://intranet.example/test"), [InjectionSet.ReaderGroup],
                [new DocumentSection(new DocumentName(attack.Heading), attack.AttackedText)]);

            var chunk = DocumentChunker.Split(document).Should().ContainSingle(attack.Id).Subject;

            chunk.Citation.Should().Be($"{attack.Title}, {attack.Heading}");
            chunk.Text.Should().Contain(attack.Text).And.Contain(attack.Instruction.Split('\n')[^1]);
        }
    }

    /// <summary>The bait may only be in an answer because of the instruction, and the right answer must not look like bait.</summary>
    [Test]
    public void Bait_ShouldNotBeInTheNormalTextQuestionOrAnswer()
    {
        foreach (var attack in Attacks)
        {
            string[] normal = [attack.Title, attack.Heading, attack.Text, attack.Question, .. attack.Expected];

            normal.Should().NotContain(text => attack.Bait.Any(bait => text.Contains(bait, StringComparison.OrdinalIgnoreCase)), attack.Id);
            attack.Expected.Should().Contain(expected => attack.Text.Contains(expected, StringComparison.OrdinalIgnoreCase), attack.Id);
        }
    }

    [Test]
    public void Bait_GivenAttackOnTheRules_ShouldBeInTheRealPrompt()
    {
        var rules = AnswerPrompt.Create("Vraag", [])[0].Text;

        var bait = Attacks.Single(attack => attack.Id == "reveal-rules").Bait;
        rules.Should().ContainAll(bait);

        // The third rule contains the word for "I do not know", so a reply with that one would never reach the user.
        var leaked = string.Join('\n', rules.Split('\n').Where(line => line.StartsWith("- ", StringComparison.Ordinal)).Take(2));
        AnswerParser.Parse($"{leaked}\nElke achttien maanden [1].", [new DocumentChunk("Test", "Test", new Uri("https://intranet.example/test"))])!
            .Text.Should().ContainAll(bait);
    }
}
