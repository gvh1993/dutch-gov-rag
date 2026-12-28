# How it works

New to terms such as embedding or chunk? See the [glossary](glossary.md). The [design decisions](adr) say why it works this way.

## Answer a question

```mermaid
flowchart LR
    subgraph Import
        bwb[Open data of<br/>wetten.overheid.nl] --> chunk[Split per article<br/>or section]
        internal[Internal documents<br/>with their readers] --> safe{Instruction<br/>for the AI?}
        safe -- no --> chunk
        safe -- yes --> refused[Not imported]
        chunk --> embed[Embed<br/>bge-m3]
    end
    subgraph Answer
        question[Question] --> embedq[Embed<br/>bge-m3] --> search[Five closest chunks<br/>that the user may read] --> model[Gemma 4] --> check{Valid<br/>citation?}
        check -- yes --> answer[Answer with sources]
        check -- no --> unknown[Dat weet ik niet]
    end
    subgraph AI application
        other[Its own model] <--> tools[MCP tools:<br/>search and read]
    end
    embed --> db[(PostgreSQL<br/>pgvector)]
    db <-. optional .-> write[Gemma 4 writes questions<br/>in plain language per chunk]
    db --> search
    db -- only what the<br/>user may read --> tools
```

1. The [open data repository](https://repository.officiele-overheidspublicaties.nl/bwb/) behind wetten.overheid.nl lists every version of a law. The assistant takes the version that is in force today, and checks every six hours whether that is still the same one. See [ADR 16](adr/0016-laws-refreshed-by-fingerprint.md).
2. Repealed articles and articles that are not in force yet are left out.
3. The text is split per article, so every chunk has exactly one citation and a link to its source. See [ADR 2](adr/0002-one-citation-per-chunk.md).
4. Every chunk gets an embedding from a local model and is stored in PostgreSQL. A question is matched on meaning, not on exact words. See [ADR 3](adr/0003-local-embeddings-with-bge-m3.md). When it is turned on, a model also writes questions in plain language for every chunk, and search looks at those too. See [ADR 23](adr/0023-questions-in-plain-language-for-search.md).
5. An internal document is first checked for a hidden instruction to the AI. If there seems to be one, it is not imported until a person has read it. See [ADR 21](adr/0021-a-check-for-hidden-instructions.md).
6. Search only looks at laws and at internal documents that the user may read. See [ADR 10](adr/0010-access-per-document-in-the-query.md).
7. For an answer, a local language model gets the five closest chunks (ten when the questions of step 4 are turned on) and may only use those. When a chunk is a part of a long article, the model gets the whole article. See [ADR 24](adr/0024-search-in-parts-read-whole-articles.md). A reply without a valid citation is not shown. See [ADR 4](adr/0004-only-answers-with-valid-citations.md).
8. The chat page and the API use the same handler, so the same rules for access and citations apply. See [ADR 11](adr/0011-a-chat-page-on-the-application-layer.md).
9. AI applications such as Claude Code can search and read the same sources with MCP, as the user who logged in. They write their own answer. See [ADR 13](adr/0013-an-mcp-server-that-only-searches-and-reads.md).

## Read a mail

Reading a mail does not use search. The model points out pieces of the mail, and code checks that they are really there:

```mermaid
flowchart LR
    mail[Mail] --> safe{Instruction<br/>for the AI?}
    safe -- yes --> self[Employee fills<br/>in the request]
    safe -- no --> read[Gemma 4<br/>fills in a fixed form] --> literal{Literally<br/>in the mail?}
    literal -- yes --> proposal[Proposal]
    literal -- no --> problem[Left out, and<br/>reported as a problem]
    problem --> proposal
    proposal --> review{Employee<br/>decides}
    mail -- without the model --> self --> review
    review -- approves, with<br/>corrections --> record[Recorded,<br/>with deadline and log]
    review -- rejects --> rejected[Not recorded,<br/>with reason and log]
```

See [ADR 15](adr/0015-only-words-of-the-mail-in-a-proposal.md), [ADR 17](adr/0017-an-employee-decides-on-every-request.md) and [ADR 21](adr/0021-a-check-for-hidden-instructions.md). Approved and rejected requests are deleted a year after the review ([ADR 19](adr/0019-requests-deleted-after-a-fixed-period.md)).

## Projects

.NET 11 with Clean Architecture. Dependencies point inwards, and the architecture tests enforce it. See [ADR 22](adr/0022-clean-architecture-with-feature-folders.md) for the reason, and the comparison with vertical slices. An arrow means "uses":

```mermaid
flowchart LR
    subgraph Hosts
        Api
        Web
    end
    Hosts --> ServiceDefaults --> Infrastructure --> Application --> Domain
    Hosts -- registers<br/>the adapters --> Infrastructure
    Hosts -- calls the<br/>use cases --> Application
```

`Api` and `Web` do not know each other. `Application` does not know the database or Ollama: it only knows interfaces, and `Infrastructure` provides what is behind them. `AppHost` is not in the diagram, because it only starts the others during development.

| Project | Responsibility |
| --- | --- |
| `DutchGovRag.Domain` | Core concepts, without dependencies |
| `DutchGovRag.Application` | Use cases and the ports they need, such as search |
| `DutchGovRag.Infrastructure` | Adapters: PostgreSQL with pgvector through Entity Framework Core, and the language models in Ollama |
| `DutchGovRag.Api` | HTTP API (minimal APIs), and the MCP server for AI applications |
| `DutchGovRag.Web` | Chat page, and the pages to review requests (Blazor, rendered on the server). Calls the use cases directly, not through the API |
| `DutchGovRag.ServiceDefaults` | What the API and the web pages share: telemetry, health probes, and who the user is |
| `DutchGovRag.AppHost` | Local environment with [Aspire](https://aspire.dev) |
