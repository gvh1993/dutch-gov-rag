using DotNet.Testcontainers.Builders;
using DutchGovRag.Application.Features.Search;
using DutchGovRag.Application.Features.WooRequests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.Keycloak;
using TUnit.Core.Interfaces;

namespace DutchGovRag.WebTests;

/// <summary>Starts the web application once, with a real Keycloak to log in, and fakes for the database and the models.</summary>
public sealed class WebFactory : WebApplicationFactory<Program>, IAsyncInitializer
{
    private const string Secret = "only-for-this-test";

    // Only the address that Keycloak knows from the realm file works.
    private static readonly Uri Address = new("http://localhost:5090");

    // Same image as the Aspire AppHost uses.
    private readonly KeycloakContainer _keycloak = new KeycloakBuilder("quay.io/keycloak/keycloak:26.8")
        .WithResourceMapping(FilePath.Of("dutch-gov-rag-realm.json"), DirectoryPath.Of("/opt/keycloak/data/import/"))
        .WithEnvironment("LOCAL_TOOLS_SECRET", Secret)
        .WithEnvironment("WEB_SECRET", Secret)
        .WithEnvironment("DEMO_USERS_ENABLED", "true")
        .WithEnvironment("DEMO_USER_PASSWORD", Secret)
        .WithCommand("--import-realm")
        .Build();

    internal FakeSources Sources { get; } = new();

    internal InMemoryWooRequests WooRequests { get; } = new();

    /// <summary>The realm at Keycloak.</summary>
    internal Uri LoginServer => new(new Uri(_keycloak.GetBaseAddress()), "realms/dutch-gov-rag");

    public async Task InitializeAsync()
    {
        await _keycloak.StartAsync();
        _ = Server;
    }

    internal TestBrowser OpenBrowser(WebApplicationFactory<Program>? web = null) => new(Address, (web ?? this).Server.CreateHandler());

    /// <summary>Opens the application as a user of the realm file, and fills in the login page of Keycloak.</summary>
    internal async Task<(TestBrowser Browser, Page Page)> LogInAsync(string user, WebApplicationFactory<Program>? web = null)
    {
        var browser = OpenBrowser(web);
        var login = await browser.OpenAsync("/");
        var page = await browser.SubmitAsync(login, "password", new() { ["username"] = user, ["password"] = Secret });

        return (browser, page);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:ragdb", "Host=127.0.0.1;Port=1");
        builder.UseSetting("ConnectionStrings:embeddings", "Endpoint=http://127.0.0.1:1;Model=unused");
        builder.UseSetting("ConnectionStrings:chat", "Endpoint=http://127.0.0.1:1;Model=unused");
        // Tests that run at the same time log in as the same user.
        builder.UseSetting("RateLimits:ModelCallsAtOnce", "100");
        builder.UseSetting("Login:Authority", LoginServer.AbsoluteUri);
        builder.UseSetting("Login:RequireHttpsMetadata", "false");
        builder.UseSetting("Login:ClientSecret", Secret);

        builder.ConfigureTestServices(services => services
            .AddSingleton<IWooRequestStore>(WooRequests)
            .AddSingleton<IChunkSearch>(Sources)
            .AddSingleton<IEmbeddingGenerator<string, Embedding<float>>>(Sources)
            .AddSingleton<IChatClient>(Sources));
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        await _keycloak.DisposeAsync();
    }
}
