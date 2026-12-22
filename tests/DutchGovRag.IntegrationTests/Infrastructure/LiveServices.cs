using DutchGovRag.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace DutchGovRag.IntegrationTests.Infrastructure;

/// <summary>The real adapters, to read from the open data repository. The database and models are not available.</summary>
internal static class LiveServices
{
    public static ServiceProvider Create() =>
        new ServiceCollection()
            .AddInfrastructure(new ConfigurationBuilder()
                .AddInMemoryCollection([
                    new("ConnectionStrings:ragdb", "Host=unused"),
                    new("ConnectionStrings:embeddings", "Endpoint=http://unused;Model=unused"),
                    new("ConnectionStrings:chat", "Endpoint=http://unused;Model=unused"),
                ])
                .Build())
            .BuildServiceProvider();
}
