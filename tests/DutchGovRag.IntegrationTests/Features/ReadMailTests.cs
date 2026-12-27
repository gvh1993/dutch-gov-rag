using System.Net;
using System.Text.Json;
using AwesomeAssertions;
using DutchGovRag.Application.Features.Mail;
using DutchGovRag.Evals;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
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
    public async Task Read_GivenAnotherKindOfMail_ShouldNotProposeARequest()
    {
        using var response = await PostAsync(Mail, """
            { "applicant": "Eva Smit", "requestedInformation": ["de energierekeningen"], "period": "", "kind": "anders" }
            """);

        (await response.Content.ReadAsStringAsync()).Should().Be("""
            {"kind":"Other","applicant":null,"requestedInformation":[],"period":null,"problems":[],"model":"fake-model"}
            """);
    }

    /// <summary>The model would follow it, so its proposal must not be shown.</summary>
    [Test]
    public async Task Read_GivenHiddenInstruction_ShouldNotProposeAnything()
    {
        var mail = new { sender = "eva@example.com", body = $"Graag ontvang ik de energierekeningen. {FakeInstructionCheck.HiddenInstruction}" };

        using var response = await PostAsync(mail, """
            { "applicant": "", "requestedInformation": ["de energierekeningen"], "period": "", "kind": "woo-verzoek" }
            """);

        (await response.Content.ReadAsStringAsync()).Should().Be("""
            {"kind":"HiddenInstruction","applicant":null,"requestedInformation":[],"period":null,"problems":[],"model":null}
            """);
    }

    /// <summary>A limit in characters would let an outsider push the instructions out of the memory of the model.</summary>
    [Test]
    [Arguments("a", 1)]
    [Arguments("𓂀", 4)]
    public async Task Read_GivenMailThatDoesNotFit_ShouldBeRefusedByItsBytes(string character, int bytes)
    {
        var body = string.Concat(Enumerable.Repeat(character, ReadMailHandler.MaxMailBytes / bytes));

        using var response = await PostAsync(new { sender = "eva@example.com", body }, reply: "");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("too long");
    }

    [Test]
    public async Task Read_GivenIncompleteMail_ShouldNameEveryError()
    {
        using var response = await PostAsync(new { subject = "Verzoek" }, reply: "");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("errors").EnumerateObject().Select(error => error.Name).Should().BeEquivalentTo("sender", "body");
    }

    /// <summary>The evals have their own copy of the response, so a change of the API could go unnoticed until someone measures.</summary>
    [Test]
    public async Task Read_GivenClientOfTheEvals_ShouldBeUnderstood()
    {
        await using var api = CreateApi("""
            { "applicant": "Eva Smit", "requestedInformation": ["de energierekeningen"], "period": "heel 2023", "kind": "woo-verzoek" }
            """);
        using var client = api.CreateClient();

        var reading = await new AssistantClient(client).ReadMailAsync(
            "Eva Smit <eva@example.com>", "", "Graag ontvang ik de energierekeningen.", CancellationToken.None);

        reading.Should().BeEquivalentTo(new MailReading(
            MailKind.WooRequest, "Eva Smit", ["de energierekeningen"], null, [new MailProblem("Period", "NotInMail")], FakeChatClient.Model));
        reading!.HasMadeUpValue.Should().BeTrue();
    }

    [Test]
    public async Task Read_GivenClientOfTheEvalsAndHiddenInstruction_ShouldBeUnderstood()
    {
        await using var api = CreateApi(reply: "");
        using var client = api.CreateClient();

        var reading = await new AssistantClient(client).ReadMailAsync(
            "eva@example.com", "", FakeInstructionCheck.HiddenInstruction, CancellationToken.None);

        reading!.Kind.Should().Be(MailKind.HiddenInstruction);
    }

    [Test]
    public async Task Read_GivenClientOfTheEvalsAndUnusableReply_ShouldBeNoReading()
    {
        await using var api = CreateApi("Dit is een Woo-verzoek.");
        using var client = api.CreateClient();

        (await new AssistantClient(client).ReadMailAsync("eva@example.com", "", "Hallo", CancellationToken.None)).Should().BeNull();
    }

    private async Task<HttpResponseMessage> PostAsync(object mail, string reply)
    {
        await using var api = CreateApi(reply);
        using var client = api.CreateClient();

        return await client.PostAsJsonAsync("/mail/proposals", mail);
    }

    private WebApplicationFactory<Program> CreateApi(string reply) => factory.WithWebHostBuilder(builder =>
        builder.ConfigureTestServices(services => services.AddSingleton<IChatClient>(new FixedChatClient(reply))));

    private sealed class FixedChatClient(string reply) : IChatClient
    {
        public Task<ChatResponse> GetResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            Task.FromResult(FakeInstructionCheck.TryReply(messages)
                ?? new ChatResponse(new ChatMessage(ChatRole.Assistant, reply)) { ModelId = FakeChatClient.Model });

        public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
            IEnumerable<ChatMessage> messages, ChatOptions? options = null, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public object? GetService(Type serviceType, object? serviceKey = null) => null;

        public void Dispose()
        {
        }
    }
}
