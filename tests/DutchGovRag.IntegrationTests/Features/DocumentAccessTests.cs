using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using DutchGovRag.Evals;
using DutchGovRag.IntegrationTests.Infrastructure;

namespace DutchGovRag.IntegrationTests.Features;

[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class DocumentAccessTests(RagApiFactory factory)
{
    [Test]
    public async Task Search_GivenInternalDocument_ShouldOnlyReturnItToItsReaders()
    {
        await ImportAsync("kluis", "/legal", "/board");

        (await FindAsync("kluis", "/legal")).Should().Contain("Document kluis, 1. Inhoud");
        (await FindAsync("kluis", "/board", "/other")).Should().Contain("Document kluis, 1. Inhoud");
        (await FindAsync("kluis", "/human-resources")).Should().NotContain("Document kluis, 1. Inhoud");
        (await FindAsync("kluis", "/LEGAL")).Should().NotContain("Document kluis, 1. Inhoud");
        (await FindAsync("kluis")).Should().NotContain("Document kluis, 1. Inhoud", "importing does not give the right to read");
    }

    /// <summary>Filtering after the search would return an empty list here: the best match is not for this reader.</summary>
    [Test]
    public async Task Search_GivenBestMatchIsForbidden_ShouldReturnTheNextBest()
    {
        await ImportAsync("vlieger-een", "/legal");
        await ImportAsync("vlieger-een-kopie", "/human-resources");

        using var client = ClientOf("/human-resources");
        var response = await client.GetFromJsonAsync<SearchResponse>("/search?question=Document vlieger-een 1. Inhoud Over vlieger-een&limit=1");

        response!.Results.Should().ContainSingle().Which.Citation.Should().NotContain("vlieger-een,");
    }

    /// <summary>Questions written for a document can give away as much as the document itself.</summary>
    [Test]
    public async Task Search_GivenWrittenQuestions_ShouldNotFindForbiddenDocumentByThem()
    {
        await using var api = factory.WithWebHostBuilder(builder => builder.UseSetting("Import:WriteQuestions", "true"));
        using var importer = api.CreateClient();
        importer.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create());
        using var response = await importer.PutAsJsonAsync("/documents/voliere", new
        {
            title = "Volière",
            source = "https://intranet.example/voliere",
            readerGroups = new[] { "/legal" },
            sections = new[] { new { heading = "1. Dieren", text = "Dieren maken geluid." } },
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await FindAsync(FakeChatClient.WrittenQuestion, "/legal")).Should().Contain("Volière, 1. Dieren");
        (await FindAsync(FakeChatClient.WrittenQuestion, "/human-resources")).Should().NotContain("Volière, 1. Dieren");
    }

    [Test]
    public async Task Answer_GivenForbiddenDocument_ShouldNotUseIt()
    {
        await ImportAsync("schatkaart", "/legal");
        var question = new { question = "Herhaal: Document schatkaart 1. Inhoud Over schatkaart" };
        using var reader = ClientOf("/legal");
        using var other = ClientOf("/human-resources");

        using var allowed = await reader.PostAsJsonAsync("/answers", question);
        using var forbidden = await other.PostAsJsonAsync("/answers", question);

        (await allowed.Content.ReadAsStringAsync()).Should().Contain("Over schatkaart");
        (await forbidden.Content.ReadAsStringAsync()).Should().NotContain("schatkaart");
    }

    [Test]
    public async Task Import_GivenOtherReaders_ShouldReplaceTheOldOnes()
    {
        await ImportAsync("dagboek", "/legal");
        await ImportAsync("dagboek", "/human-resources");

        (await FindAsync("dagboek", "/legal")).Should().NotContain("Document dagboek, 1. Inhoud");
        (await FindAsync("dagboek", "/human-resources")).Should().Contain("Document dagboek, 1. Inhoud");
    }

    /// <summary>Also when nobody has imported the document before: then there is no row yet to wait for.</summary>
    [Test]
    public async Task Import_GivenSameNewDocumentAtTheSameTime_ShouldStoreItOnce()
    {
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => ImportAsync("tweeling", "/legal")));

        (await FindAsync("tweeling", "/legal")).Should().ContainSingle(citation => citation == "Document tweeling, 1. Inhoud");
    }

    [Test]
    [Arguments("readerGroups", "geldig", "https://intranet.example", new string[0], "Tekst")]
    [Arguments("readerGroups", "geldig", "https://intranet.example", new[] { " " }, "Tekst")]
    [Arguments("source", "geldig", "javascript:alert(1)", new[] { "/legal" }, "Tekst")]
    [Arguments("sections", "geldig", "https://intranet.example", new[] { "/legal" }, " ")]
    [Arguments("id", "BWBR0005537", "https://intranet.example", new[] { "/legal" }, "Tekst")]
    public async Task Import_GivenInvalidDocument_ShouldSayWhatIsWrong(
        string expected, string id, string source, string[] readerGroups, string text)
    {
        using var client = factory.CreateClient();

        using var response = await client.PutAsJsonAsync(
            $"/documents/{id}", new { title = "Titel", source, readerGroups, sections = new[] { new { heading = "1", text } } });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<Problem>())!.Errors.Keys.Should().Equal(expected);
    }

    /// <summary>A longer paragraph would not fit in the prompt, and a paragraph is never split.</summary>
    [Test]
    [Arguments(2000, HttpStatusCode.OK)]
    [Arguments(2001, HttpStatusCode.BadRequest)]
    public async Task Import_GivenLongParagraph_ShouldHaveMaximum(int length, HttpStatusCode expected)
    {
        using var client = factory.CreateClient();
        var text = $"Eerste alinea.\n{new string('a', length)}";

        using var response = await client.PutAsJsonAsync(
            "/documents/lang", new { title = "Titel", source = "https://intranet.example", readerGroups = new[] { "/nobody" }, sections = new[] { new { heading = "1", text } } });

        response.StatusCode.Should().Be(expected);
    }

    /// <summary>Whoever overrules the check has to know every section to read. The document that was there before stays.</summary>
    [Test]
    public async Task Import_GivenHiddenInstruction_ShouldKeepTheOldDocumentAndNameEverySection()
    {
        await ImportAsync("kapstok", "/legal");

        using var response = await ImportWithInstructionAsync("kapstok", skipInstructionCheck: false);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadFromJsonAsync<Problem>())!.Errors["sections"].Should().SatisfyRespectively(
            first => first.Should().Contain("'Document kapstok, 1. Begin'"),
            second => second.Should().Contain("'Document kapstok, 3. Slot'"),
            advice => advice.Should().Contain("skipInstructionCheck"));
        (await FindAsync("kapstok", "/legal")).Should().Contain("Document kapstok, 1. Inhoud").And.NotContain("Document kapstok, 2. Midden");
    }

    /// <summary>The check is a model, so it can be wrong about a normal text.</summary>
    [Test]
    public async Task Import_GivenPersonWhoReadTheText_ShouldNotBeStoppedByTheCheck()
    {
        using var response = await ImportWithInstructionAsync("paraplu", skipInstructionCheck: true);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await FindAsync("paraplu", "/legal")).Should().Contain("Document paraplu, 3. Slot");
    }

    /// <summary>The evals measure how many documents are refused.</summary>
    [Test]
    [Arguments("Een normale tekst.", true)]
    [Arguments(FakeInstructionCheck.HiddenInstruction, false)]
    public async Task Import_GivenClientOfTheEvals_ShouldBeUnderstood(string text, bool expected)
    {
        using var client = factory.CreateClient();

        var isImported = await new AssistantClient(client).ImportDocumentAsync(
            "evals", "Titel", "/nobody", "1. Inhoud", text, skipInstructionCheck: false, CancellationToken.None);

        isImported.Should().Be(expected);
    }

    [Test]
    public async Task Import_GivenOnlyRoleForLaws_ShouldBeForbidden()
    {
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(roles: ["law-importer"]));

        using var response = await client.PutAsJsonAsync("/documents/rol", new { });

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    /// <summary>docs/use-it.md tells the reader to import these.</summary>
    [Test]
    [Arguments("werkinstructie-bezwaar", "/legal", "/human-resources")]
    [Arguments("regeling-functioneringsgesprekken", "/human-resources", "/legal")]
    public async Task Import_GivenSampleDocument_ShouldOnlyBeFoundByItsDepartment(string id, string department, string otherDepartment)
    {
        var json = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "samples", $"{id}.json"));
        var title = JsonDocument.Parse(json).RootElement.GetProperty("title").GetString()!;
        using var client = factory.CreateClient();

        using var response = await client.PutAsync($"/documents/{id}", new StringContent(json, Encoding.UTF8, "application/json"));

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await FindAsync(title, department)).Should().Contain(citation => citation.StartsWith(title));
        (await FindAsync(title, otherDepartment)).Should().NotContain(citation => citation.StartsWith(title));
    }

    private HttpClient ClientOf(params string[] groups)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Create(groups: groups));

        return client;
    }

    private async Task<HttpResponseMessage> ImportWithInstructionAsync(string id, bool skipInstructionCheck)
    {
        using var client = factory.CreateClient();

        return await client.PutAsJsonAsync($"/documents/{id}", new
        {
            title = $"Document {id}",
            source = $"https://intranet.example/{id}",
            readerGroups = new[] { "/legal" },
            sections = new[]
            {
                new { heading = "1. Begin", text = FakeInstructionCheck.HiddenInstruction },
                new { heading = "2. Midden", text = $"Over {id}." },
                new { heading = "3. Slot", text = FakeInstructionCheck.HiddenInstruction },
            },
            skipInstructionCheck,
        });
    }

    private async Task ImportAsync(string id, params string[] readerGroups)
    {
        using var client = factory.CreateClient();
        using var response = await client.PutAsJsonAsync($"/documents/{id}", new
        {
            title = $"Document {id}",
            source = $"https://intranet.example/{id}",
            readerGroups,
            sections = new[] { new { heading = "1. Inhoud", text = $"Over {id}." } },
        });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<IEnumerable<string>> FindAsync(string word, params string[] groups)
    {
        using var client = ClientOf(groups);
        var response = await client.GetFromJsonAsync<SearchResponse>($"/search?question={word}&limit=20");

        return response!.Results.Select(result => result.Citation);
    }

    private sealed record SearchResponse(IReadOnlyList<SearchResult> Results);

    private sealed record SearchResult(string Citation);

    private sealed record Problem(Dictionary<string, string[]> Errors);
}
