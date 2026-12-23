using System.Net;
using AwesomeAssertions;
using DutchGovRag.IntegrationTests.Infrastructure;

namespace DutchGovRag.IntegrationTests.Features;

[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class AnswerQuestionTests(RagApiFactory factory)
{
    [Test]
    public async Task Answer_GivenMatchingLaw_ShouldCiteItsArticle()
    {
        factory.Laws.Set("BWBR0000003", "Ballonwet", "Een luchtballon is rood.", "Een tractor is groen.");
        using var client = factory.CreateClient();
        using var import = await client.PutAsync("/laws/BWBR0000003", content: null);

        using var response = await client.PostAsJsonAsync("/answers", new { question = "Herhaal: een luchtballon is rood" });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<AnswerResponse>()).Should().BeEquivalentTo(new AnswerResponse(
            Found: true,
            "Een luchtballon is rood. [1]",
            [new Source(1, "Ballonwet, Artikel 1", "https://wetten.overheid.nl/BWBR0000003#1")],
            FakeChatClient.Model));
    }

    [Test]
    public async Task Answer_GivenModelDoesNotKnow_ShouldSaySoWithoutSources()
    {
        factory.Laws.Set("BWBR0000004", "Molenwet", "Een molen draait.");
        using var client = factory.CreateClient();
        using var import = await client.PutAsync("/laws/BWBR0000004", content: null);

        using var response = await client.PostAsJsonAsync("/answers", new { question = "Hoe bak ik een appeltaart?" });

        var answer = await response.Content.ReadFromJsonAsync<AnswerResponse>();
        answer!.Found.Should().BeFalse();
        answer.Answer.Should().StartWith("Dat weet ik niet.");
        answer.Sources.Should().BeEmpty();
        answer.Model.Should().BeNull();
    }

    [Test]
    [Arguments(" ")]
    [Arguments(null)]
    public async Task Answer_GivenNoQuestion_ShouldBeBadRequest(string? question)
    {
        using var client = factory.CreateClient();

        using var response = await client.PostAsJsonAsync("/answers", new { question });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private sealed record AnswerResponse(bool Found, string Answer, IReadOnlyList<Source> Sources, string? Model);

    private sealed record Source(int Number, string Citation, string Link);
}
