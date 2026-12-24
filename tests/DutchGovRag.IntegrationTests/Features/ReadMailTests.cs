using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace DutchGovRag.IntegrationTests.Features;

[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class ReadMailTests(RagApiFactory factory)
{
    private static readonly object Mail = new
    {
        sender = "Eva Smit <eva@example.com>",
        body = "Graag ontvang ik de energierekeningen van het zwembad.",
    };

    [Test]
    public async Task Read_GivenRequest_ShouldOnlyProposeWhatIsInTheMail()
    {
        using var response = await PostAsync(Mail, """
            { "applicant": "Eva Smit", "requestedInformation": ["de energierekeningen van het zwembad"], "period": "heel 2023", "kind": "woo-verzoek" }
            """);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var proposal = await response.Content.ReadFromJsonAsync<JsonElement>();
        proposal.GetRawText().Should().Be("""
            {"kind":"WooRequest","applicant":"Eva Smit","requestedInformation":["de energierekeningen van het zwembad"],"period":null,"problems":[{"field":"Period","reason":"NotInMail"}],"model":"fake-model"}
            """);
    }

    [Test]
    public async Task Read_GivenUnusableReply_ShouldBeBadGateway()
    {
        using var response = await PostAsync(Mail, "Dit is een Woo-verzoek.");

        response.StatusCode.Should().Be(HttpStatusCode.BadGateway);
        response.Content.Headers.ContentType!.MediaType.Should().Be("application/problem+json");
    }

    [Test]
    public async Task Read_GivenIncompleteMail_ShouldNameEveryError()
    {
        using var response = await PostAsync(new { subject = new string('a', 501) }, reply: "");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("errors").EnumerateObject().Select(error => error.Name).Should().BeEquivalentTo("sender", "subject", "body");
    }

    private async Task<HttpResponseMessage> PostAsync(object mail, string reply)
    {
        await using var api = factory.WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<IChatClient>(new FixedChatClient(reply))));
        using var client = api.CreateClient();

        return await client.PostAsJsonAsync("/mail/proposals", mail);
    }

    private sealed class FixedChatClient(string reply) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChatResponse(new ChatMessage(ChatRole.Assistant, reply)) { ModelId = FakeChatClient.Model });

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
