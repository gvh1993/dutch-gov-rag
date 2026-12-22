using System.Net;
using AwesomeAssertions;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace DutchGovRag.IntegrationTests;

[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class HealthEndpointTests(RagApiFactory factory)
{
    // Nothing listens on port 1, so connecting fails immediately.
    private const string UnreachableDatabase = "Host=127.0.0.1;Port=1;Username=none;Password=none;Database=none";

    [Test]
    public async Task Readiness_GivenDatabaseWithPgvector_ShouldBeHealthy()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Test]
    public async Task Readiness_GivenDatabaseWithoutPgvector_ShouldBeUnavailable()
    {
        await using var plainPostgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
        await plainPostgres.StartAsync();
        await using var api = WithDatabase(plainPostgres.GetConnectionString());
        using var client = api.CreateClient();

        using var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Test]
    public async Task Readiness_GivenDatabaseUnreachable_ShouldBeUnavailable()
    {
        await using var api = WithDatabase(UnreachableDatabase);
        using var client = api.CreateClient();

        using var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Test]
    public async Task Liveness_GivenDatabaseUnreachable_ShouldStayHealthy()
    {
        await using var api = WithDatabase(UnreachableDatabase);
        using var client = api.CreateClient();

        using var response = await client.GetAsync("/health/live");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private WebApplicationFactory<Program> WithDatabase(string connectionString) =>
        factory.WithWebHostBuilder(builder => builder
            // In Development the API creates the schema when it starts, which these databases do not allow.
            .UseEnvironment("Production")
            .UseSetting("ConnectionStrings:ragdb", connectionString));
}
