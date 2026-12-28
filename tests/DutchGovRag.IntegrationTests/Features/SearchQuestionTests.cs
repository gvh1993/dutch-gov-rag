using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using AwesomeAssertions;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Application.Features.SearchQuestions;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace DutchGovRag.IntegrationTests.Features;

/// <summary>
/// Search with questions in plain language. Each test has a database of its own, because the questions only count when
/// every text has them.
/// </summary>
[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class SearchQuestionTests(RagApiFactory factory)
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    private static readonly Reader Lawyer = new("id-1", ["/legal"]);

    /// <summary>The text of the first chunk is closer to what is asked, but the second one has a question that is the same.</summary>
    [Test]
    public async Task Search_GivenQuestionsForEveryText_ShouldFindTheTextWithTheClosestQuestion()
    {
        await using var api = await StartApiAsync("questions_all", isEnabled: true, new QuestionWriter { IsSilent = true });
        await ImportAsync(api, "wet", [Reader.Everyone], ("Vlak", Vector(0.7f, 0.714f)), ("Ver", Vector(0.6f, 0.8f)));
        await AddQuestionsAsync(api, "Vlak", Vector(0, 1));
        await AddQuestionsAsync(api, "Ver", Vector(0, 1), Vector(1, 0));

        var results = await SearchAsync(api, Lawyer);

        results.Select(result => result.Chunk.Text).Should().Equal("Ver", "Vlak");
        results[0].Similarity.Should().BeApproximately((0.6 + 1) / 2, 0.001, "it is the average of the text and the closest question");
    }

    /// <summary>
    /// Otherwise a new document could not be found until the model has written its questions. With them, the second text would
    /// win: 0.8 on average against 0.7.
    /// </summary>
    [Test]
    public async Task Search_GivenOneTextWithoutQuestions_ShouldOnlyCompareTheTexts()
    {
        await using var api = await StartApiAsync("questions_some", isEnabled: true, new QuestionWriter { IsSilent = true });
        await ImportAsync(api, "wet", [Reader.Everyone], ("Vlak", Vector(0.7f, 0.714f)), ("Ver", Vector(0.6f, 0.8f)));
        await AddQuestionsAsync(api, "Ver", Vector(1, 0));

        var results = await SearchAsync(api, Lawyer);

        results.Select(result => result.Chunk.Text).Should().Equal("Vlak", "Ver");
        results[0].Similarity.Should().BeApproximately(0.7, 0.001);
    }

    [Test]
    public async Task Search_GivenDocumentOfOthers_ShouldNotReturnItNorWaitForItsQuestions()
    {
        await using var api = await StartApiAsync("questions_access", isEnabled: true, new QuestionWriter { IsSilent = true });
        await ImportAsync(api, "wet", [Reader.Everyone], ("Vlak", Vector(0.7f, 0.714f)), ("Ver", Vector(0.6f, 0.8f)));
        await ImportAsync(api, "geheim", ["/board"], ("Geheim", Vector(1, 0)), ("Geheim zonder vraag", Vector(1, 0)));
        await AddQuestionsAsync(api, "Vlak", Vector(0, 1));
        await AddQuestionsAsync(api, "Ver", Vector(1, 0));
        await AddQuestionsAsync(api, "Geheim", Vector(1, 0));

        var results = await SearchAsync(api, Lawyer);

        results.Select(result => result.Chunk.Text).Should().Equal("Ver", "Vlak");
    }

    /// <summary>The questions stay in the database when someone turns them off. With them, the second text would win.</summary>
    [Test]
    public async Task Search_GivenQuestionsTurnedOff_ShouldOnlyCompareTheTexts()
    {
        await using var api = await StartApiAsync("questions_turned_off");
        await ImportAsync(api, "wet", [Reader.Everyone], ("Vlak", Vector(0.7f, 0.714f)), ("Ver", Vector(0.6f, 0.8f)));
        await AddQuestionsAsync(api, "Vlak", Vector(0, 1));
        await AddQuestionsAsync(api, "Ver", Vector(1, 0));

        var results = await SearchAsync(api, Lawyer);

        results.Select(result => result.Chunk.Text).Should().Equal("Vlak", "Ver");
    }

    /// <summary>Writing them takes a model much longer than the rest of an import.</summary>
    [Test]
    public async Task Import_GivenLawImportedBefore_ShouldKeepTheQuestionsOfTextsThatStayTheSame()
    {
        await using var api = await StartApiAsync("questions_again");
        await ImportAsync(api, "wet", [Reader.Everyone], ("Blijft", Vector(0, 1)), ("Blijft", Vector(0, 1)), ("Oud", Vector(0, 1)));
        await AddQuestionsAsync(api, "Blijft", Vector(1, 0));
        await AddQuestionsAsync(api, "Oud", Vector(1, 0));

        await ImportAsync(api, "wet", [Reader.Everyone], ("Blijft", Vector(0, 1)), ("Blijft", Vector(0, 1)), ("Nieuw", Vector(0, 1)));
        await ImportAsync(api, "wet", [Reader.Everyone], ("Blijft", Vector(0, 1)), ("Blijft", Vector(0, 1)), ("Nieuw", Vector(0, 1)));

        (await FindWithoutQuestionsAsync(api)).Should().ContainSingle().Which.Text.Should().Be("Nieuw");
        (await CountQuestionsAsync(api)).Should().Be(2, "both chunks with the same text have one question, also after a second import");
    }

    /// <summary>Vectors of two models cannot be compared, so the questions of the old model would make search worse.</summary>
    [Test]
    public async Task Import_GivenAnotherEmbeddingModel_ShouldDropTheQuestions()
    {
        await using var api = await StartApiAsync("questions_model");
        await ImportAsync(api, "wet", [Reader.Everyone], ("Blijft", Vector(0, 1)));
        await AddQuestionsAsync(api, "Blijft", Vector(1, 0));

        await ImportAsync(api, "wet", [Reader.Everyone], ("Blijft", Vector(1, 0)));

        (await CountQuestionsAsync(api)).Should().Be(0);
    }

    [Test]
    public async Task Add_GivenChunkThatWasReplaced_ShouldDoNothing()
    {
        await using var api = await StartApiAsync("questions_replaced");
        await ImportAsync(api, "wet", [Reader.Everyone], ("Oud", Vector(1, 0)));
        var old = (await FindWithoutQuestionsAsync(api)).Single();
        await ImportAsync(api, "wet", [Reader.Everyone], ("Nieuw", Vector(1, 0)));

        await StoreOf(api).AddAsync(old.Id, [new EmbeddedQuestion("Vraag?", Vector(1, 0))], CancellationToken.None);

        (await CountQuestionsAsync(api)).Should().Be(0);
    }

    [Test]
    public async Task Service_GivenEnabled_ShouldWriteQuestionsAfterAnImportAndUseThem()
    {
        await using var api = await StartApiAsync("questions_service", isEnabled: true);
        using var client = api.CreateClient();
        factory.Laws.Set("BWBR0000060", "Hoorwet", "Een belanghebbende wordt gehoord.", "Een paraplu is mondeling.");

        (await client.PutAsync("/laws/BWBR0000060", content: null)).EnsureSuccessStatusCode();
        await WaitUntilAsync(async () => await CountQuestionsAsync(api) == 2);

        var response = await client.GetFromJsonAsync<SearchResponse>("/search?question=mag ik het mondeling vertellen&limit=1");
        response!.Results.Should().ContainSingle().Which.Citation.Should().Be("Hoorwet, Artikel 1");
    }

    /// <summary>One difficult text must not stop the others, nor keep the model busy every time.</summary>
    [Test]
    [Arguments("Mislukt", "questions_failed")]
    [Arguments("Leeg", "questions_empty")]
    public async Task Service_GivenTextThatGoesWrong_ShouldDoTheOthersAndNotTryItAgainSoon(string text, string database)
    {
        var writer = new QuestionWriter();
        await using var api = await StartApiAsync(database, isEnabled: true, writer);
        await ImportAsync(api, "wet", [Reader.Everyone], (text, Vector(0, 1)), ("Goed", Vector(0, 1)));

        await WaitUntilAsync(async () => await CountQuestionsAsync(api) == 1);
        // Longer than the interval.
        await Task.Delay(TimeSpan.FromSeconds(3));

        (await FindWithoutQuestionsAsync(api)).Should().ContainSingle().Which.Text.Should().Be(text);
        writer.Texts.Should().BeEquivalentTo(text, "Goed");
    }

    /// <summary>For example when Ollama starts again. The text is fine, so it must not wait an hour.</summary>
    [Test]
    public async Task Service_GivenModelThatWasAway_ShouldTryTheTextAgainAtTheNextCheck()
    {
        var writer = new QuestionWriter();
        await using var api = await StartApiAsync("questions_away", isEnabled: true, writer);

        await ImportAsync(api, "wet", [Reader.Everyone], ("Eerst weg", Vector(0, 1)));

        await WaitUntilAsync(async () => await CountQuestionsAsync(api) == 1);
        writer.Texts.Should().Equal("Eerst weg", "Eerst weg");
    }

    [Test]
    public async Task Service_GivenDefaultSettings_ShouldNotWriteQuestions()
    {
        await using var api = await StartApiAsync("questions_off", isEnabled: null);
        using var client = api.CreateClient();
        factory.Laws.Set("BWBR0000061", "Pleinwet", "Een plein is leeg.");

        (await client.PutAsync("/laws/BWBR0000061", content: null)).EnsureSuccessStatusCode();
        // Longer than the interval.
        await Task.Delay(TimeSpan.FromSeconds(2));

        (await CountQuestionsAsync(api)).Should().Be(0);
    }

    private static ReadOnlyMemory<float> Vector(float first, float second)
    {
        var vector = new float[1024];
        vector[0] = first;
        vector[1] = second;

        return vector;
    }

    private static ISearchQuestionStore StoreOf(WebApplicationFactory<Program> api) => api.Services.GetRequiredService<ISearchQuestionStore>();

    private static async Task<IReadOnlyList<ChunkWithoutQuestions>> FindWithoutQuestionsAsync(WebApplicationFactory<Program> api)
    {
        var chunks = new List<ChunkWithoutQuestions>();
        while (await StoreOf(api).FindChunkWithoutQuestionsAsync(chunks.Select(chunk => chunk.Id).ToHashSet(), CancellationToken.None) is { } chunk)
        {
            chunks.Add(chunk);
        }

        return chunks;
    }

    private static Task ImportAsync(
        WebApplicationFactory<Program> api, string id, string[] readerGroups, params (string Text, ReadOnlyMemory<float> Embedding)[] chunks) =>
        api.Services.GetRequiredService<IChunkWriter>().ReplaceAsync(
            id, readerGroups, sourceFingerprint: null,
            [.. chunks.Select(chunk => new EmbeddedChunk(new DocumentChunk("Wet, Artikel 1", chunk.Text, new Uri("https://example.com")), chunk.Embedding))],
            CancellationToken.None);

    /// <summary>Gives every chunk with this text a question per embedding.</summary>
    private static async Task AddQuestionsAsync(WebApplicationFactory<Program> api, string text, params ReadOnlyMemory<float>[] embeddings)
    {
        var chunks = await FindWithoutQuestionsAsync(api);
        foreach (var chunk in chunks.Where(chunk => chunk.Text == text))
        {
            await StoreOf(api).AddAsync(
                chunk.Id, [.. embeddings.Select((embedding, index) => new EmbeddedQuestion($"Vraag {index}?", embedding))], CancellationToken.None);
        }
    }

    /// <summary>Asks for the direction (1, 0).</summary>
    private static Task<IReadOnlyList<SearchResult>> SearchAsync(WebApplicationFactory<Program> api, Reader reader) =>
        api.Services.GetRequiredService<IChunkSearch>().FindNearestAsync(Vector(1, 0), reader, limit: 20, CancellationToken.None);

    private static async Task<long> CountQuestionsAsync(WebApplicationFactory<Program> api)
    {
        await using var command = api.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand("SELECT count(*) FROM search_questions");

        return (long)(await command.ExecuteScalarAsync())!;
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!await condition())
        {
            // Throws when the time is up.
            await Task.Delay(TimeSpan.FromMilliseconds(200), timeout.Token);
        }
    }

    /// <param name="database">The name of a new database.</param>
    /// <param name="isEnabled">Null for the default setting.</param>
    /// <param name="writer">The model that writes the questions, when a test needs a special one.</param>
    private async Task<WebApplicationFactory<Program>> StartApiAsync(string database, bool? isEnabled = false, QuestionWriter? writer = null)
    {
        await using (var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand($"CREATE DATABASE {database}"))
        {
            await command.ExecuteNonQueryAsync();
        }

        var connection = new NpgsqlConnectionStringBuilder(factory.ConnectionString) { Database = database };

        return factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:ragdb", connection.ConnectionString);
            builder.UseSetting("SearchQuestions:Interval", "00:00:01");
            if (isEnabled is not null)
            {
                builder.UseSetting("SearchQuestions:Enabled", isEnabled.ToString());
            }

            builder.ConfigureTestServices(services => services.AddSingleton<IChatClient>(writer ?? new QuestionWriter()));
        });
    }

    /// <summary>Writes a question that has none of the words of the law about a hearing, and an unrelated one for every other text.</summary>
    private sealed class QuestionWriter : IChatClient
    {
        /// <summary>Never gives a usable reply, for a test that adds the questions itself.</summary>
        public bool IsSilent { get; init; }

        /// <summary>The texts that it got.</summary>
        public ConcurrentQueue<string> Texts { get; } = [];

        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            var text = messages.Last().Text;
            Texts.Enqueue(text);
            if (text == "Mislukt")
            {
                throw new TimeoutException();
            }

            if (text == "Eerst weg" && Texts.Count == 1)
            {
                throw new HttpRequestException("Connection refused");
            }

            if (IsSilent || text == "Leeg")
            {
                return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, "")));
            }

            var question = text.Contains("gehoord") ? "Mag ik het mondeling vertellen" : "Welke kleur heeft regen";

            return Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, $$"""{ "questions": ["{{question}}"] }""")));
        }

        public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            foreach (var update in (await GetResponseAsync(messages, options, cancellationToken)).ToChatResponseUpdates())
            {
                yield return update;
            }
        }

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }

    private sealed record SearchResponse(IReadOnlyList<FoundText> Results);

    private sealed record FoundText(string Citation);
}
