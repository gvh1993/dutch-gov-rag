using System.Net;
using AwesomeAssertions;
using DutchGovRag.Infrastructure;
using DutchGovRag.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Testcontainers.PostgreSql;

namespace DutchGovRag.IntegrationTests;

[ClassDataSource<RagApiFactory>(Shared = SharedType.PerTestSession)]
public class HealthEndpointTests(RagApiFactory factory)
{
    [Test]
    public async Task Readiness_GivenDatabaseWithPgvector_ShouldBeHealthy()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    /// <summary>Without the API, because that does not start on such a database.</summary>
    [Test]
    public async Task HealthCheck_GivenDatabaseWithoutPgvector_ShouldBeUnhealthy()
    {
        await using var plainPostgres = new PostgreSqlBuilder("postgres:18-alpine").Build();
        await plainPostgres.StartAsync();
        await using var services = new ServiceCollection()
            .AddLogging()
            .AddInfrastructure(new ConfigurationBuilder()
                .AddInMemoryCollection([
                    new("ConnectionStrings:ragdb", plainPostgres.GetConnectionString()),
                    new("ConnectionStrings:embeddings", "Endpoint=http://unused;Model=unused"),
                    new("ConnectionStrings:chat", "Endpoint=http://unused;Model=unused"),
                ])
                .Build())
            .BuildServiceProvider();

        var report = await services.GetRequiredService<HealthCheckService>().CheckHealthAsync();

        report.Status.Should().Be(HealthStatus.Unhealthy);
    }
}
