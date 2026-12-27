using System.Net;
using AwesomeAssertions;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace DutchGovRag.IntegrationTests;

[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class RateLimitTests(RagApiFactory factory)
{
    [Test]
    public async Task Request_GivenLimitPerMinuteReached_ShouldBeRefusedWithTimeToWait()
    {
        await using var api = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimits:RequestsPerMinute", "2"));
        // Every client is another user.
        using var busyUser = api.CreateClient();
        using var otherUser = api.CreateClient();
        await SearchAsync(busyUser);
        await SearchAsync(busyUser);

        using var refused = await busyUser.GetAsync("/search?question=ballon");

        refused.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        refused.Headers.RetryAfter!.Delta.Should().BePositive().And.BeLessThanOrEqualTo(TimeSpan.FromMinutes(1));
        refused.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
        (await SearchAsync(otherUser)).Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task HealthProbe_GivenManyRequests_ShouldNotBeLimited()
    {
        await using var api = factory.WithWebHostBuilder(builder => builder.UseSetting("RateLimits:RequestsPerMinute", "1"));
        using var probe = api.CreateClient();
        probe.DefaultRequestHeaders.Authorization = null;

        for (var i = 0; i < 3; i++)
        {
            using var response = await probe.GetAsync("/health/live");
            response.StatusCode.Should().Be(HttpStatusCode.OK);
        }
    }

    [Test]
    public async Task Answer_GivenAnswerInProgress_ShouldBeRefusedForThatUserOnly()
    {
        factory.Laws.Set("BWBR0000030", "Wachtwet", "Wachten duurt lang.");
        using var model = new WaitingChatClient();
        await using var api = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IChatClient>(model)));
        using var user = api.CreateClient();
        using var otherUser = api.CreateClient();
        using var import = await user.PutAsync("/laws/BWBR0000030", content: null);

        var first = AskAsync(user);
        await model.WaitForCallAsync();

        (await AskAsync(user)).Should().Be(HttpStatusCode.TooManyRequests);
        using var mail = await user.PostAsJsonAsync("/mail/proposals", new { sender = "eva@example.com", body = "Graag het advies." });
        mail.StatusCode.Should().Be(HttpStatusCode.TooManyRequests, "it is the same language model");
        using var document = await user.PutAsJsonAsync("/documents/wachten", new
        {
            title = "Wachten",
            source = "https://intranet.example",
            readerGroups = new[] { "/legal" },
            sections = new[] { new { heading = "1", text = "Tekst" } },
        });
        document.StatusCode.Should().Be(HttpStatusCode.TooManyRequests, "the same model checks the document");
        (await SearchAsync(user)).Should().Be(HttpStatusCode.OK, "searching does not need the language model");
        var other = AskAsync(otherUser);
        await model.WaitForCallAsync();

        model.Finish();
        (await first).Should().Be(HttpStatusCode.OK);
        (await other).Should().Be(HttpStatusCode.OK);
        (await AskAsync(user)).Should().Be(HttpStatusCode.OK, "the first answer is finished");
    }

    private static async Task<HttpStatusCode> SearchAsync(HttpClient client)
    {
        using var response = await client.GetAsync("/search?question=ballon");

        return response.StatusCode;
    }

    private static async Task<HttpStatusCode> AskAsync(HttpClient client)
    {
        using var response = await client.PostAsJsonAsync("/answers", new { question = "Hoe lang duurt wachten?" });

        return response.StatusCode;
    }

    /// <summary>A language model that keeps writing until the test says that it is finished.</summary>
    private sealed class WaitingChatClient : IChatClient
    {
        private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);

        private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly SemaphoreSlim _calls = new(0);

        public async Task WaitForCallAsync() =>
            (await _calls.WaitAsync(Timeout)).Should().BeTrue("the API should call the model");

        public void Finish() => _finished.SetResult();

        public async Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default)
        {
            _calls.Release();
            await _finished.Task.WaitAsync(Timeout, cancellationToken);

            return new ChatResponse(new ChatMessage(ChatRole.Assistant, "ONBEKEND"));
        }

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose() => _calls.Dispose();
    }
}
