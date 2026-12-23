// Local development environment: PostgreSQL with pgvector, Ollama and the API, with the Aspire dashboard for logs and health.
// Run with `dotnet run --project src/DutchGovRag.AppHost` (or `aspire run`).
// Options: `-- --Gpu Nvidia` (or AMD), `-- --ChatModel <name>` and `-- --WriteQuestions true`; see the README.
var builder = DistributedApplication.CreateBuilder(args);

// The integration tests use the same image (RagApiFactory).
var postgres = builder.AddPostgres("postgres")
    .WithImage("pgvector/pgvector", "1.0.0-pg18")
    // Not WithDataVolume(): that mounts /var/lib/postgresql/data, which the PostgreSQL 18 images refuse.
    .WithVolume("dutch-gov-rag-postgres", "/var/lib/postgresql")
    .WithLifetime(ContainerLifetime.Persistent);

var database = postgres.AddDatabase("ragdb");

// Downloads the models (see the README for their size) on the first start.
// A fixed port, so the evals can find the judge. Not the default 11434: an Ollama outside Docker already uses that.
var ollama = builder.AddOllama("ollama", port: 11435)
    .WithDataVolume("dutch-gov-rag-ollama")
    .WithLifetime(ContainerLifetime.Persistent);

// Off by default: Docker refuses to start the container when it cannot find the GPU.
if (builder.Configuration["Gpu"] is { } gpu)
{
    ollama.WithGPUSupport(Enum.Parse<OllamaGpuVendor>(gpu, ignoreCase: true));
}

var embeddings = ollama.AddModel("embeddings", "bge-m3");
var chat = ollama.AddModel("chat", builder.Configuration["ChatModel"] ?? "gemma4:e2b");

builder.AddDotnetProject("api", "../DutchGovRag.Api/DutchGovRag.Api.csproj")
    .WithReference(database)
    .WaitFor(database)
    .WithReference(embeddings)
    .WaitFor(embeddings)
    .WithReference(chat)
    .WaitFor(chat)
    .WithEnvironment("Import__WriteQuestions", builder.Configuration["WriteQuestions"] ?? "false")
    .WithHttpHealthCheck("/health/ready");

builder.Build().Run();
