using System.Diagnostics;
using System.Globalization;
using AwesomeAssertions;
using DutchGovRag.Infrastructure;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Logs;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;

namespace DutchGovRag.IntegrationTests.Features;

/// <summary>What the API records about a question. The model clients are real here; only the server behind them is fake.</summary>
/// <remarks>Not in parallel: meters are shared by the whole process, so tests would count each other's tokens.</remarks>
[NotInParallel]
[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class TelemetryTests(RagApiFactory factory)
{
    [Test]
    public async Task Trace_GivenAnsweredQuestion_ShouldShowModelsWithTokensAndDatabase()
    {
        factory.Laws.Set("BWBR0000010", "Vliegerwet", "Een vlieger heeft een staart.");
        await using var api = new RecordingApi(factory, answer: "Een vlieger heeft een staart. [1]");
        await api.SendAsync(client => client.PutAsync("/laws/BWBR0000010", content: null));

        var trace = await api.SendAsync(client => client.PostAsJsonAsync("/answers", new { question = "Wat heeft een vlieger?" }));

        var chat = trace.Should().ContainSingle(span => Equals(span.GetTagItem("gen_ai.operation.name"), "chat")).Subject;
        chat.GetTagItem("gen_ai.response.model").Should().Be(FakeOllamaHandler.ChatModel);
        chat.GetTagItem("gen_ai.usage.input_tokens").Should().Be(FakeOllamaHandler.InputTokens);
        chat.GetTagItem("gen_ai.usage.output_tokens").Should().Be(FakeOllamaHandler.OutputTokens);

        var embedding = trace.Should().ContainSingle(span => Equals(span.GetTagItem("gen_ai.operation.name"), "embeddings")).Subject;
        embedding.GetTagItem("gen_ai.usage.input_tokens").Should().Be(FakeOllamaHandler.InputTokens);

        trace.Should().Contain(span => span.Source.Name == "Npgsql");
    }

    [Test]
    public async Task Telemetry_GivenQuestion_ShouldNotContainQuestionSourceOrAnswer()
    {
        factory.Laws.Set("BWBR0000011", "Paspoortwet", "Brontekstwoord.");
        await using var api = new RecordingApi(factory, answer: "Antwoordwoord. [1]");
        await api.SendAsync(client => client.PutAsync("/laws/BWBR0000011", content: null));

        await api.SendAsync(client => client.PostAsJsonAsync("/answers", new { question = "Vraagwoord?" }));
        await api.SendAsync(client => client.GetAsync("/search?question=Vraagwoord"));

        var recorded = api.ReadEverything();
        recorded.Should().Contain("/answers").And.Contain("/search", "otherwise this test proves nothing");
        recorded.Should().NotContainEquivalentOf("Vraagwoord");
        recorded.Should().NotContainEquivalentOf("Brontekstwoord");
        recorded.Should().NotContainEquivalentOf("Antwoordwoord");
    }

    [Test]
    public async Task Telemetry_GivenMcpToolCalls_ShouldNotContainArgumentsOrSource()
    {
        factory.Laws.Set("BWBR0000013", "Zegelwet", "Bronwoordmcp.");
        await using var api = new RecordingApi(factory, answer: "");
        await api.SendAsync(client => client.PutAsync("/laws/BWBR0000013", content: null));

        await api.SendAsync(client => CallToolAsync(client, "search_sources", new { question = "Vraagwoordmcp?" }));
        await api.SendAsync(client => CallToolAsync(client, "search_sources", new { question = "Vraagwoordmcp?", limit = 0 }));
        await api.SendAsync(client => CallToolAsync(client, "search_sources", new { question = "Vraagwoordmcp?", limit = "Vraagwoordmcp" }));
        await api.SendAsync(client => CallToolAsync(client, "read_source", new { citation = "Zegelwet, Artikel 1" }));
        await api.SendAsync(client => CallToolAsync(client, "read_source", new { citation = "Vraagwoordmcp" }));

        var recorded = api.ReadEverything();
        recorded.Should().Contain("url.path=/mcp", "otherwise this test proves nothing");
        recorded.Should().NotContainEquivalentOf("Vraagwoordmcp").And.NotContainEquivalentOf("Bronwoordmcp");
    }

    [Test]
    public async Task Telemetry_GivenMail_ShouldNotContainMailOrProposal()
    {
        // One reply for both calls to the model: the check for a hidden instruction, and the proposal.
        await using var api = new RecordingApi(factory, answer: """
            { "isForAi": false, "applicant": "Mailwoord", "requestedInformation": ["Mailwoord", "Verzonnenwoord"], "period": "", "kind": "woo-verzoek" }
            """);

        var trace = await api.SendAsync(client => client.PostAsJsonAsync("/mail/proposals", new { sender = "Mailwoord", subject = "Mailwoord", body = "Mailwoord" }));

        var recorded = api.ReadEverything();
        recorded.Should().Contain("/mail/proposals", "otherwise this test proves nothing");
        trace.Count(span => Equals(span.GetTagItem("gen_ai.operation.name"), "chat")).Should().Be(2, "without a proposal this test proves nothing");
        recorded.Should().NotContainEquivalentOf("Mailwoord").And.NotContainEquivalentOf("Verzonnenwoord");
    }

    [Test]
    public async Task Metrics_GivenTwoQuestions_ShouldAddUpTheirTokens()
    {
        factory.Laws.Set("BWBR0000012", "Fietswet", "Een fiets heeft een bel.");
        await using var api = new RecordingApi(factory, answer: "Een fiets heeft een bel. [1]");
        await api.SendAsync(client => client.PutAsync("/laws/BWBR0000012", content: null));

        await api.SendAsync(client => client.PostAsJsonAsync("/answers", new { question = "Wat heeft een fiets?" }));
        // An export in between, because after that the metric of a disposed client would start again at zero.
        api.CollectMetrics();
        await api.SendAsync(client => client.PostAsJsonAsync("/answers", new { question = "Heeft een fiets een bel?" }));

        api.OutputTokens().Should().Be(2 * FakeOllamaHandler.OutputTokens);
    }

    [Test]
    public async Task Trace_GivenHealthProbe_ShouldNotBeRecorded()
    {
        await using var api = new RecordingApi(factory, answer: "");

        await api.SendWithoutTraceAsync(client => client.GetAsync("/health/ready"));
        await api.SendAsync(client => client.GetAsync("/search?question=vlieger"));

        api.ReadEverything().Should().Contain("url.path=/search").And.NotContain("url.path=/health").And.NotContain("pg_available_extensions");
    }

    private static Task<HttpResponseMessage> CallToolAsync(HttpClient client, string tool, object arguments)
    {
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json, text/event-stream");

        return client.PostAsJsonAsync("/mcp", new { jsonrpc = "2.0", id = 1, method = "tools/call", @params = new { name = tool, arguments } });
    }

    /// <summary>The API with the real model clients, which keeps its telemetry in memory.</summary>
    private sealed class RecordingApi : IAsyncDisposable
    {
        private readonly Recording<Activity> _spans = [];
        private readonly Recording<LogRecord> _logs = [];
        private readonly Recording<MetricSnapshot> _metrics = [];
        private readonly WebApplicationFactory<Program> _factory;

        public RecordingApi(RagApiFactory factory, string answer) =>
            _factory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            {
                // Undo the fakes of the factory, which leaves the registrations of the application.
                RemoveLast<IChatClient>(services);
                RemoveLast<IEmbeddingGenerator<string, Embedding<float>>>(services);

                foreach (var name in new[] { InfrastructureServiceCollection.ChatConnectionStringName, InfrastructureServiceCollection.EmbeddingsConnectionStringName })
                {
                    services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => new FakeOllamaHandler(answer));
                }

                // Aspire uses this sampler too. The default one would hide the children of a span that is left out.
                services.ConfigureOpenTelemetryTracerProvider(tracing => tracing.SetSampler(new AlwaysOnSampler()).AddInMemoryExporter(_spans));
                services.ConfigureOpenTelemetryLoggerProvider(logging => logging.AddInMemoryExporter(_logs));
                services.ConfigureOpenTelemetryMeterProvider(metrics => metrics.AddInMemoryExporter(_metrics));
            }));

        /// <returns>The spans of this request.</returns>
        public async Task<IReadOnlyList<Activity>> SendAsync(Func<HttpClient, Task<HttpResponseMessage>> send)
        {
            var traceId = await SendWithoutTraceAsync(send);

            // The span of the request itself ends just after the response has been sent.
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (!_spans.Any(span => span.TraceId == traceId && span.Kind == ActivityKind.Server))
            {
                await Task.Delay(TimeSpan.FromMilliseconds(10), timeout.Token);
            }

            return [.. _spans.Where(span => span.TraceId == traceId)];
        }

        public async Task<ActivityTraceId> SendWithoutTraceAsync(Func<HttpClient, Task<HttpResponseMessage>> send)
        {
            var traceId = ActivityTraceId.CreateRandom();
            using var client = _factory.CreateClient();
            client.DefaultRequestHeaders.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");

            using var response = await send(client);
            response.IsSuccessStatusCode.Should().BeTrue("the API replied {0}", response.StatusCode);

            return traceId;
        }

        public void CollectMetrics() => _factory.Services.GetRequiredService<MeterProvider>().ForceFlush();

        /// <returns>The total in the last export.</returns>
        public double OutputTokens()
        {
            _metrics.Clear();
            CollectMetrics();

            return _metrics
                .Where(metric => metric.Name == "gen_ai.client.token.usage")
                .SelectMany(metric => metric.MetricPoints)
                .Where(point => ReadTags(point).Contains("gen_ai.token.type=output"))
                .Sum(point => point.GetHistogramSum());
        }

        /// <returns>All spans, logs and metrics as text.</returns>
        public string ReadEverything()
        {
            CollectMetrics();

            var spans = _spans.SelectMany(span => span.TagObjects
                .Concat(span.Events.SelectMany(spanEvent => spanEvent.Tags))
                .Select(Format)
                .Concat([span.DisplayName, span.StatusDescription ?? ""]));
            var logs = _logs.SelectMany(log => (log.Attributes ?? [])
                .Select(Format)
                .Concat([log.Body ?? "", log.FormattedMessage ?? "", log.Exception?.ToString() ?? ""]));
            var metrics = _metrics.SelectMany(metric => metric.MetricPoints).SelectMany(ReadTags);

            return string.Join('\n', spans.Concat(logs).Concat(metrics));
        }

        public ValueTask DisposeAsync() => _factory.DisposeAsync();

        private static List<string> ReadTags(MetricPoint point)
        {
            var tags = new List<string>();
            foreach (var tag in point.Tags)
            {
                tags.Add(Format(tag));
            }

            return tags;
        }

        private static string Format(KeyValuePair<string, object?> tag) =>
            string.Create(CultureInfo.InvariantCulture, $"{tag.Key}={tag.Value}");

        private static void RemoveLast<TService>(IServiceCollection services) =>
            services.Remove(services.Last(service => service.ServiceType == typeof(TService)));
    }
}
