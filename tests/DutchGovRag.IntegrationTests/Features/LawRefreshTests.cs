using AwesomeAssertions;
using DutchGovRag.Application.Features.Import;
using DutchGovRag.Domain.Legislation;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace DutchGovRag.IntegrationTests.Features;

/// <summary>The refresh in the background, in a database of its own: it would also refresh the laws of the other tests.</summary>
[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class LawRefreshTests(RagApiFactory factory)
{
    private const string Id = "BWBR0000042";

    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    [Test]
    public async Task Refresh_GivenLawThatChanges_ShouldFollowTheSourceWithoutANewImport()
    {
        await using var api = await StartApiAsync("refresh_law");
        using var client = api.CreateClient();
        factory.Laws.Set(Id, "Ballonwet", "Een ballon is rood.");
        (await client.PutAsync($"/laws/{Id}", content: null)).EnsureSuccessStatusCode();

        factory.Laws.Set(Id, "Ballonwet", "Een ballon is blauw.");
        await WaitUntilAsync(client, found => found is [var text] && text.Contains("blauw"));
        // Otherwise every check would make the same embeddings again.
        (await ReadFingerprintAsync(api)).Should().Be("Een ballon is blauw.");

        factory.Laws.Repeal(Id);
        await WaitUntilAsync(client, found => found is []);
        (await ReadFingerprintAsync(api)).Should().BeNull();

        // The law had no text, so this only works when it is still known.
        factory.Laws.Set(Id, "Ballonwet", "Een ballon is blauw.");
        await WaitUntilAsync(client, found => found is [var text] && text.Contains("blauw"));
    }

    [Test]
    public async Task Refresh_GivenInternalDocument_ShouldLeaveItAlone()
    {
        await using var api = await StartApiAsync("refresh_document");
        using var client = api.CreateClient();
        factory.Laws.Set("BWBR0000041", "Vlotwet", "Een vlot is van hout.");
        (await client.PutAsJsonAsync("/documents/werkinstructie-ballon", new
        {
            title = "Werkinstructie",
            source = "https://intranet.example/ballon",
            readerGroups = new[] { "everyone" },
            sections = new[] { new { heading = "Ballon", text = "Een ballon is van ons." } },
        })).EnsureSuccessStatusCode();
        (await client.PutAsync("/laws/BWBR0000041", content: null)).EnsureSuccessStatusCode();

        // When the change of the law is there, the refresh has seen the document as well.
        factory.Laws.Set("BWBR0000041", "Vlotwet", "Een vlot is van riet.");
        await WaitUntilAsync(client, found => found.Any(text => text.Contains("riet")));

        (await SearchAsync(client)).Should().Contain(text => text.Contains("Een ballon is van ons."));
    }

    /// <summary>For example because the database is gone for a moment. Only the refresh reads the law, so a text means that it went on.</summary>
    [Test]
    public async Task Refresh_GivenCheckThatFails_ShouldTryAgain()
    {
        factory.Laws.Set("BWBR0000043", "Vliegerwet", "Een vlieger is geel.");
        await using var api = (await StartApiAsync("refresh_failure")).WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IImportedLaws>(new LawsThatFailOnce("BWBR0000043"))));
        using var client = api.CreateClient();

        await WaitUntilAsync(client, found => found is [var text] && text.Contains("geel"));
    }

    private static async Task<string?> ReadFingerprintAsync(WebApplicationFactory<Program> api) =>
        (await api.Services.GetRequiredService<IImportedLaws>().GetAllAsync(CancellationToken.None))
            .Should().ContainSingle().Which.Fingerprint;

    private static async Task WaitUntilAsync(HttpClient client, Func<IReadOnlyList<string>, bool> condition)
    {
        using var timeout = new CancellationTokenSource(Timeout);
        while (!condition(await SearchAsync(client)))
        {
            // Throws when the time is up.
            await Task.Delay(TimeSpan.FromMilliseconds(200), timeout.Token);
        }
    }

    /// <summary>Everything in this small database.</summary>
    private static async Task<IReadOnlyList<string>> SearchAsync(HttpClient client)
    {
        var response = await client.GetFromJsonAsync<SearchResponse>("/search?question=ballon&limit=20");

        return [.. response!.Results.Select(result => result.Text)];
    }

    private async Task<WebApplicationFactory<Program>> StartApiAsync(string database)
    {
        await using (var command = factory.Services.GetRequiredService<NpgsqlDataSource>().CreateCommand($"CREATE DATABASE {database}"))
        {
            await command.ExecuteNonQueryAsync();
        }

        var connection = new NpgsqlConnectionStringBuilder(factory.ConnectionString) { Database = database };

        return factory.WithWebHostBuilder(builder => builder
            .UseSetting("ConnectionStrings:ragdb", connection.ConnectionString)
            // Every 200 ms a search, so the default of 60 requests per minute is too few.
            .UseSetting("RateLimits:RequestsPerMinute", "1000")
            .UseSetting("LawRefresh:Enabled", "true")
            .UseSetting("LawRefresh:Interval", "00:00:01"));
    }

    private sealed class LawsThatFailOnce(string id) : IImportedLaws
    {
        private bool _failed;

        public Task<IReadOnlyList<ImportedLaw>> GetAllAsync(CancellationToken cancellationToken)
        {
            if (!_failed)
            {
                _failed = true;
                throw new InvalidOperationException("The database does not respond.");
            }

            return Task.FromResult<IReadOnlyList<ImportedLaw>>([new ImportedLaw(new BwbId(id), Fingerprint: null)]);
        }
    }

    private sealed record SearchResponse(IReadOnlyList<SearchResult> Results);

    private sealed record SearchResult(string Text);
}
