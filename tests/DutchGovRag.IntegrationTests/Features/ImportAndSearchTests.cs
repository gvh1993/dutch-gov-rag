using System.Net;
using AwesomeAssertions;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace DutchGovRag.IntegrationTests.Features;

[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class ImportAndSearchTests(RagApiFactory factory)
{
    [Test]
    public async Task Search_GivenImportedLaw_ShouldReturnBestMatchFirstWithItsSource()
    {
        factory.Laws.Set("BWBR0000001", "Fietswet", "Een fiets heeft een bel.", "Een kano heeft een peddel.");
        using var client = factory.CreateClient();

        using var import = await client.PutAsync("/laws/BWBR0000001", content: null);
        var response = await client.GetFromJsonAsync<SearchResponse>("/search?question=heeft een kano een peddel?&limit=2");

        import.StatusCode.Should().Be(HttpStatusCode.OK);
        (await import.Content.ReadFromJsonAsync<ImportResponse>())
            .Should().Be(new ImportResponse("Fietswet", new DateOnly(2026, 1, 1), Articles: 2, Chunks: 2, Questions: 0));
        response!.Results.Should().HaveCount(2).And.BeInDescendingOrder(result => result.Similarity);
        response.Results[0].Citation.Should().Be("Fietswet, Artikel 2");
        response.Results[0].Text.Should().Contain("Een kano heeft een peddel.");
        response.Results[0].Source.Should().Be("https://wetten.overheid.nl/BWBR0000001#2");
    }

    [Test]
    public async Task Import_GivenLawImportedBefore_ShouldReplaceIt()
    {
        using var client = factory.CreateClient();

        factory.Laws.Set("BWBR0000002", "Zeppelinwet", "Oude zeppelin regel.");
        using var first = await client.PutAsync("/laws/BWBR0000002", content: null);
        factory.Laws.Set("BWBR0000002", "Zeppelinwet", "Nieuwe zeppelin regel.");
        using var second = await client.PutAsync("/laws/BWBR0000002", content: null);

        var response = await client.GetFromJsonAsync<SearchResponse>("/search?question=zeppelin&limit=20");

        second.StatusCode.Should().Be(HttpStatusCode.OK);
        response!.Results.Where(result => result.Citation.StartsWith("Zeppelinwet", StringComparison.Ordinal))
            .Should().ContainSingle().Which.Text.Should().Contain("Nieuwe");
    }

    [Test]
    public async Task Search_GivenLawWithWrittenQuestions_ShouldFindTheArticleOnceByItsQuestion()
    {
        factory.Laws.Set("BWBR0000005", "Vogelwet", "Dieren maken geluid.");
        await using var api = factory.WithWebHostBuilder(builder => builder.UseSetting("Import:WriteQuestions", "true"));
        using var client = api.CreateClient();

        using var import = await client.PutAsync("/laws/BWBR0000005", content: null);
        using var importAgain = await client.PutAsync("/laws/BWBR0000005", content: null);
        var response = await client.GetFromJsonAsync<SearchResponse>($"/search?question={FakeChatClient.WrittenQuestion}&limit=20");

        (await importAgain.Content.ReadFromJsonAsync<ImportResponse>())!.Questions.Should().Be(1);
        response!.Results[0].Citation.Should().Be("Vogelwet, Artikel 1");
        response.Results[0].Similarity.Should().Be(1);
        response.Results[0].Text.Should().Contain("Dieren maken geluid.").And.NotContain("papegaai");
        response.Results.Should().ContainSingle(result => result.Citation == "Vogelwet, Artikel 1");
    }

    [Test]
    [Arguments("BWBR9999999", HttpStatusCode.NotFound)]
    [Arguments("awb", HttpStatusCode.BadRequest)]
    public async Task Import_GivenUnusableId_ShouldFail(string id, HttpStatusCode expected)
    {
        using var client = factory.CreateClient();

        using var response = await client.PutAsync($"/laws/{id}", content: null);

        response.StatusCode.Should().Be(expected);
    }

    [Test]
    public async Task Import_GivenProduction_ShouldAcceptLawsButNoDocuments()
    {
        factory.Laws.Set("BWBR0000050", "Verhuiswet", "Een verhuizing begint met een doos.");
        await using var api = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Production"));
        using var client = api.CreateClient();

        using var law = await client.PutAsync("/laws/BWBR0000050", content: null);
        using var document = await client.PutAsync("/documents/handleiding", content: null);

        law.StatusCode.Should().Be(HttpStatusCode.OK);
        document.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Test]
    [Arguments("")]
    [Arguments("?question=%20")]
    [Arguments("?question=fiets&limit=0")]
    [Arguments("?question=fiets&limit=21")]
    public async Task Search_GivenInvalidQuery_ShouldBeBadRequest(string query)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync($"/search{query}");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private sealed record ImportResponse(string Title, DateOnly ValidFrom, int Articles, int Chunks, int Questions);

    private sealed record SearchResponse(IReadOnlyList<SearchResult> Results);

    private sealed record SearchResult(string Citation, string Source, string Text, double Similarity);
}
