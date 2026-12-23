using System.Net;
using System.Text;
using System.Text.Json.Nodes;

namespace DutchGovRag.IntegrationTests.Infrastructure;

/// <summary>
/// Replies like the HTTP API of Ollama, with a fixed answer and fixed numbers of tokens. Unlike the other fakes it
/// leaves the real model clients in place, to test what they add, such as telemetry.
/// </summary>
internal sealed class FakeOllamaHandler(string answer) : HttpMessageHandler
{
    public const string ChatModel = "fake-chat";
    public const string EmbeddingModel = "fake-embeddings";
    public const int InputTokens = 1200;
    public const int OutputTokens = 80;

    private const int Dimensions = 1024;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
        var reply = request.RequestUri!.AbsolutePath switch
        {
            "/api/embed" => Embeddings(body["input"]!.AsArray().Count),
            "/api/chat" => Chat(),
            var path => throw new NotSupportedException($"The fake does not support {path}."),
        };

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(reply.ToJsonString() + "\n", Encoding.UTF8, "application/json"),
        };
    }

    private static JsonObject Embeddings(int count) => new()
    {
        ["model"] = EmbeddingModel,
        ["embeddings"] = new JsonArray([.. Enumerable.Range(0, count).Select(_ =>
            new JsonArray([.. Enumerable.Repeat(1f, Dimensions).Select(value => JsonValue.Create(value))]))]),
        ["prompt_eval_count"] = InputTokens,
    };

    private JsonObject Chat() => new()
    {
        ["model"] = ChatModel,
        ["created_at"] = "2026-01-01T00:00:00Z",
        ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = answer },
        ["done"] = true,
        ["done_reason"] = "stop",
        ["prompt_eval_count"] = InputTokens,
        ["eval_count"] = OutputTokens,
    };
}
