// Local development environment: PostgreSQL with pgvector, Ollama, Keycloak, the API and the web application, with the Aspire dashboard for logs and health.
// Run with `dotnet run --project src/DutchGovRag.AppHost` (or `aspire run`).
// Options: `-- --Gpu Nvidia` (or AMD), `-- --ChatModel <name>` and `-- --SearchQuestions true`; see docs/use-it.md.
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

// The login server. It has no volume: every start imports the realm again, so the file is always what runs.
// A fixed port, because the address is part of every token and the evals use it too. The tests use the same image (KeycloakServer, WebFactory).
#pragma warning disable ASPIRECERTIFICATES001 // WithoutHttpsCertificate is still experimental.
var keycloak = builder.AddKeycloak("keycloak", port: 8180)
    // The default tag of the integration can change with an update of Aspire.
    .WithImageTag("26.8")
    // Plain HTTP on this machine only: otherwise curl and the evals must trust the development certificate of Aspire.
    .WithoutHttpsCertificate()
    .WithRealmImport("keycloak")
    // Not real secrets: this Keycloak only listens on this machine, and the evals must know the first value.
    // The realm file has no secrets in it, so another environment has to choose its own.
    .WithEnvironment("LOCAL_TOOLS_SECRET", "local-development-only")
    .WithEnvironment("WEB_SECRET", "local-development-only")
    // The people to try the chat page with. They are off unless this is set.
    .WithEnvironment("DEMO_USERS_ENABLED", "true")
    .WithEnvironment("DEMO_USER_PASSWORD", "demo");
#pragma warning restore ASPIRECERTIFICATES001

var realm = ReferenceExpression.Create($"{keycloak.GetEndpoint("http")}/realms/dutch-gov-rag");

// Off by default: writing the questions takes hours without a GPU. The answers only get better when the model also gets
// more than the usual five texts (ADR 23), so this one option sets both.
var searchQuestions = bool.Parse(builder.Configuration["SearchQuestions"] ?? "false");
var sourceCount = searchQuestions ? "10" : "5";

var api = builder.AddDotnetProject("api", "../DutchGovRag.Api/DutchGovRag.Api.csproj")
    .WithReference(database)
    .WaitFor(database)
    .WithReference(embeddings)
    .WaitFor(embeddings)
    .WithReference(chat)
    .WaitFor(chat)
    .WithEnvironment("SearchQuestions__Enabled", searchQuestions ? "true" : "false")
    .WithEnvironment("Answers__SourceCount", sourceCount)
    .WithEnvironment("Authentication__Schemes__Bearer__Authority", realm)
    // Without this setting the API refuses a login server without HTTPS.
    .WithEnvironment("Authentication__Schemes__Bearer__RequireHttpsMetadata", "false")
    .WaitFor(keycloak)
    .WithHttpHealthCheck("/health/ready");

// A fixed port (launchSettings.json), because the login server only sends users back to an address that it knows.
builder.AddDotnetProject("web", "../DutchGovRag.Web/DutchGovRag.Web.csproj")
    .WithReference(database)
    .WithReference(embeddings)
    .WithReference(chat)
    // Not to call it: the API creates the tables, and importing goes through it.
    .WaitFor(api)
    .WithEnvironment("Answers__SourceCount", sourceCount)
    .WithEnvironment("Login__Authority", realm)
    .WithEnvironment("Login__RequireHttpsMetadata", "false")
    .WithEnvironment("Login__ClientSecret", "local-development-only")
    .WaitFor(keycloak)
    .WithHttpHealthCheck("/health/ready");

builder.Build().Run();
