// Local development environment: PostgreSQL with pgvector, Ollama and the API, with the Aspire dashboard for logs and health.
// Run with `dotnet run --project src/DutchGovRag.AppHost` (or `aspire run`).
var builder = DistributedApplication.CreateBuilder(args);

// The integration tests use the same image (RagApiFactory).
var postgres = builder.AddPostgres("postgres")
    .WithImage("pgvector/pgvector", "1.0.0-pg18")
    // Not WithDataVolume(): that mounts /var/lib/postgresql/data, which the PostgreSQL 18 images refuse.
    .WithVolume("dutch-gov-rag-postgres", "/var/lib/postgresql")
    .WithLifetime(ContainerLifetime.Persistent);

var database = postgres.AddDatabase("ragdb");

// Downloads the model (about 1.2 GB) on the first start.
var embeddings = builder.AddOllama("ollama")
    .WithDataVolume("dutch-gov-rag-ollama")
    .WithLifetime(ContainerLifetime.Persistent)
    .AddModel("embeddings", "bge-m3");

builder.AddDotnetProject("api", "../DutchGovRag.Api/DutchGovRag.Api.csproj")
    .WithReference(database)
    .WaitFor(database)
    .WithReference(embeddings)
    .WaitFor(embeddings)
    .WithHttpHealthCheck("/health/ready");

builder.Build().Run();
