# Dutch Gov RAG

A retrieval-augmented generation (RAG) assistant that answers questions about Dutch laws, regulations and government policy. It uses public sources only, such as [wetten.overheid.nl](https://wetten.overheid.nl), and cites the source of every answer.

> **Status: work in progress.** The assistant can read laws and split them into chunks. It cannot search them or answer questions yet; see the [roadmap](#roadmap).

## Architecture

.NET 11 with Clean Architecture. Dependencies point inwards, and the architecture tests enforce it.

| Project | Responsibility |
| --- | --- |
| `DutchGovRag.Domain` | Core concepts, without dependencies |
| `DutchGovRag.Application` | Use cases and the ports they need, such as search |
| `DutchGovRag.Infrastructure` | Adapters: PostgreSQL with pgvector, later the language models |
| `DutchGovRag.Api` | HTTP API (minimal APIs) |
| `DutchGovRag.AppHost` | Local environment with [Aspire](https://aspire.dev) |

Design decisions are recorded in [docs/adr](docs/adr).

## How laws are read

1. The [open data repository](https://repository.officiele-overheidspublicaties.nl/bwb/) behind wetten.overheid.nl lists every version of a law. The assistant takes the version that is in force on a given date.
2. Repealed articles and articles that are not in force yet are left out.
3. The text is split per article, so every chunk has exactly one citation and a link to its source. See [ADR 2](docs/adr/0002-one-citation-per-chunk.md).

Annexes are not included yet.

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

The integration tests start their own PostgreSQL containers, so Docker must be running. CI runs the build and tests on every pull request.

Tests in the category `Live` use the real government sites, to check that the open data still has the expected format and that the cited links show the right article. They run weekly and when the code that reads laws changes. To leave them out locally:

```bash
dotnet test --solution DutchGovRag.slnx --treenode-filter "/*/*/*/*[Category!=Live]"
```

## Roadmap

- [x] **0. Foundation:** solution structure, local environment, CI with build and tests
- [ ] **1. Basic RAG:** ingest and chunk documents, local embeddings with Ollama, answers with citations
- [ ] **2. Evals:** a fixed question set, scored with an LLM as judge
- [ ] **3. Safety and observability:** guardrails, an MCP server, OpenTelemetry
- [ ] **4. Production:** evals in the pipeline, deployment to Azure Container Apps

## License

[MIT](LICENSE)
