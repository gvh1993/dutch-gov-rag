using DutchGovRag.Application.Features.Import;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;
using TUnit.Core.Interfaces;

namespace DutchGovRag.IntegrationTests.Infrastructure;

/// <summary>
/// Starts one PostgreSQL container with pgvector and one API host for the whole test session.
/// The external services, the open data repository and the language models, are replaced by predictable fakes.
/// Clients have a token with every role; the tests create the tokens themselves, without a login server.
/// </summary>
public sealed class RagApiFactory : WebApplicationFactory<Program>, IAsyncInitializer
{
    // Same image as the Aspire AppHost uses.
    private readonly PostgreSqlContainer _database = new PostgreSqlBuilder("pgvector/pgvector:1.0.0-pg18").Build();

    /// <summary>The laws that the API can import.</summary>
    public FakeLawSource Laws { get; } = new();

    /// <summary>For tests that need a database of their own on the same server.</summary>
    public string ConnectionString => _database.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _database.StartAsync();

        // Start the API now: tests that run in parallel would otherwise each try to start it.
        _ = Server;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Importing internal documents is only possible in Development.
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:ragdb", _database.GetConnectionString());
        builder.UseSetting("ConnectionStrings:embeddings", "Endpoint=http://127.0.0.1:1;Model=unused");
        builder.UseSetting("ConnectionStrings:chat", "Endpoint=http://127.0.0.1:1;Model=unused");

        // It would refresh the laws of every test that uses this database. LawRefreshTests turns it on.
        builder.UseSetting("LawRefresh:Enabled", "false");

        builder.UseSetting("Authentication:Schemes:Bearer:Authority", TestTokens.Issuer);

        // Aspire asks for the text of messages and for complete addresses. The API must not record questions even then.
        Environment.SetEnvironmentVariable("OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT", "true");
        builder.UseSetting("OTEL_DOTNET_EXPERIMENTAL_ASPNETCORE_DISABLE_URL_QUERY_REDACTION", "true");

        builder.ConfigureTestServices(services => services
            .Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options => options.Configuration = TestTokens.Provider)
            .AddSingleton<ILawSource>(Laws)
            .AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(new WordEmbeddingGenerator())
            .AddSingleton<IChatClient>(new FakeChatClient()));
    }

    protected override void ConfigureClient(HttpClient client)
    {
        base.ConfigureClient(client);
        client.DefaultRequestHeaders.Authorization = new("Bearer", TestTokens.Create());
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _database.DisposeAsync();
    }
}
