# Dutch Gov RAG

A retrieval-augmented generation (RAG) assistant that answers questions about Dutch laws, regulations and government policy. It uses public sources only, such as [wetten.overheid.nl](https://wetten.overheid.nl), and cites the source of every answer.

> **Status: work in progress.** The assistant answers questions from the laws that you import. The quality of the answers is not measured yet; see the [roadmap](#roadmap).

## Architecture

.NET 11 with Clean Architecture. Dependencies point inwards, and the architecture tests enforce it.

| Project | Responsibility |
| --- | --- |
| `DutchGovRag.Domain` | Core concepts, without dependencies |
| `DutchGovRag.Application` | Use cases and the ports they need, such as search |
| `DutchGovRag.Infrastructure` | Adapters: PostgreSQL with pgvector, and the language models in Ollama |
| `DutchGovRag.Api` | HTTP API (minimal APIs) |
| `DutchGovRag.AppHost` | Local environment with [Aspire](https://aspire.dev) |

Design decisions are recorded in [docs/adr](docs/adr).

## How it works

1. The [open data repository](https://repository.officiele-overheidspublicaties.nl/bwb/) behind wetten.overheid.nl lists every version of a law. The assistant takes the version that is in force on a given date.
2. Repealed articles and articles that are not in force yet are left out.
3. The text is split per article, so every chunk has exactly one citation and a link to its source. See [ADR 2](docs/adr/0002-one-citation-per-chunk.md).
4. Every chunk gets an embedding from a local model and is stored in PostgreSQL. A question is matched on meaning, not on exact words. See [ADR 3](docs/adr/0003-local-embeddings-with-bge-m3.md).
5. For an answer, a local language model gets the five closest chunks and may only use those. A reply without a valid citation is not shown. See [ADR 4](docs/adr/0004-only-answers-with-valid-citations.md).

Annexes are not included yet.

## Getting started

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and Docker.

```bash
dotnet run --project src/DutchGovRag.AppHost
```

This starts PostgreSQL with pgvector, Ollama and the API. The first start downloads the language models (about 5.8 GB). The console shows the address of the Aspire dashboard, which links to all of them.

Import a law by its BWB id, the number in its address on wetten.overheid.nl, and ask a question. The address of the API is in the dashboard; this example uses `http://localhost:5080`:

```bash
# Wet open overheid. Takes about half a minute on a CPU; a large law takes several minutes.
curl -X PUT http://localhost:5080/laws/BWBR0045754

curl http://localhost:5080/answers --json '{"question":"Binnen hoeveel tijd moet de overheid op mijn Woo-verzoek beslissen?"}'
```

| Endpoint | Purpose |
| --- | --- |
| `PUT /laws/{id}` | Import or replace a law (Development only) |
| `POST /answers` | Answer a question, with citations |
| `GET /search?question=...&limit=5` | The articles closest to a question, with their source |
| `/health/live` | The process responds |
| `/health/ready` | PostgreSQL is reachable and offers pgvector |

## Tests

```bash
dotnet test --solution DutchGovRag.slnx
```

The integration tests start their own PostgreSQL containers, so Docker must be running. CI runs the build and tests on every pull request.

Tests in the category `Live` use the real open data repository, to check that the data still has the expected format. They run weekly and when the code that reads laws changes. To leave them out locally:

```bash
dotnet test --solution DutchGovRag.slnx --treenode-filter "/*/*/*/*[Category!=Live]"
```

## Roadmap

- [x] **0. Foundation:** solution structure, local environment, CI with build and tests
- [x] **1. Basic RAG:** ingest and chunk documents, local embeddings with Ollama, answers with citations
- [ ] **2. Evals:** a fixed question set, scored with an LLM as judge
- [ ] **3. Safety and observability:** guardrails, an MCP server, OpenTelemetry
- [ ] **4. Production:** evals in the pipeline, deployment to Azure Container Apps

## License

[MIT](LICENSE)
