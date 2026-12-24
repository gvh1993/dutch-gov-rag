using DotNet.Testcontainers.Builders;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.Keycloak;
using TUnit.Core.Interfaces;

namespace DutchGovRag.IntegrationTests.Infrastructure;

/// <summary>A real Keycloak with the realm of the local environment, for the tests that check whether that realm and the API match.</summary>
public sealed class KeycloakServer : IAsyncInitializer, IAsyncDisposable
{
    /// <summary>The secret of the clients and the password of the demo users.</summary>
    public const string Secret = "only-for-this-test";

    // Same image as the Aspire AppHost uses.
    private readonly KeycloakContainer _container = new KeycloakBuilder("quay.io/keycloak/keycloak:26.8")
        .WithResourceMapping(FilePath.Of("dutch-gov-rag-realm.json"), DirectoryPath.Of("/opt/keycloak/data/import/"))
        .WithEnvironment("LOCAL_TOOLS_SECRET", Secret)
        .WithEnvironment("DEMO_USERS_ENABLED", "true")
        .WithEnvironment("DEMO_USER_PASSWORD", Secret)
        .WithCommand("--import-realm")
        .Build();

    public Uri Authority => new(new Uri(_container.GetBaseAddress()), "realms/dutch-gov-rag");

    public Task InitializeAsync() => _container.StartAsync();

    /// <summary>The API of <paramref name="factory"/>, but with the tokens of this server instead of those of the tests.</summary>
    public WebApplicationFactory<Program> Protect(WebApplicationFactory<Program> factory) =>
        factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
            {
                options.Authority = Authority.AbsoluteUri;
                options.RequireHttpsMetadata = false;
                // Undo the fake of the factory, so the API downloads the real one.
                options.Configuration = null;
            })));

    public ValueTask DisposeAsync() => _container.DisposeAsync();
}
