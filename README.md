# Dutch Gov RAG

A retrieval-augmented generation (RAG) assistant that answers questions about Dutch laws, regulations and government policy. It uses public sources only, such as [wetten.overheid.nl](https://wetten.overheid.nl), and cites the source of every answer.

> **Status: foundation.** The solution structure, local environment and CI are in place. The assistant cannot answer questions yet; see the [roadmap](#roadmap).

## Architecture

.NET 11 with Clean Architecture. Dependencies point inwards, and the architecture tests enforce it.

| Project | Responsibility |
| --- | --- |
| `DutchGovRag.Domain` | Core concepts, without dependencies |
| `DutchGovRag.Application` | Use cases and the ports they need, such as search |
| `DutchGovRag.Infrastructure` | Adapters: PostgreSQL with pgvector, later the language models |
| `DutchGovRag.Api` | HTTP API (minimal APIs) |
| `DutchGovRag.AppHost` | Local environment with [Aspire](https://aspire.dev) |

`Domain` and `Application` are still empty: they get their first types with the first use case. Design decisions are recorded in [docs/adr](docs/adr).

## Getting started

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and Docker.

```bash
dotnet run --project src/DutchGovRag.AppHost
```

This starts PostgreSQL with pgvector and the API. The console shows the address of the Aspire dashboard, which links to both.

| Endpoint | Purpose |
| --- | --- |
| `/health/live` | The process responds |
| `/health/ready` | PostgreSQL is reachable and offers pgvector |

## Tests

```bash
dotnet test --solution DutchGovRag.slnx
```

The integration tests start their own PostgreSQL containers, so Docker must be running. CI runs the same build and tests on every pull request.

## Roadmap

- [x] **0. Foundation:** solution structure, local environment, CI with build and tests
- [ ] **1. Basic RAG:** ingest and chunk documents, local embeddings with Ollama, answers with citations
- [ ] **2. Evals:** a fixed question set, scored with an LLM as judge
- [ ] **3. Safety and observability:** guardrails, an MCP server, OpenTelemetry
- [ ] **4. Production:** evals in the pipeline, deployment to Azure Container Apps

## License

[MIT](LICENSE)
