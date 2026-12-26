# Dutch Gov RAG

[![CI](https://github.com/gvh1993/dutch-gov-rag/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/gvh1993/dutch-gov-rag/actions/workflows/ci.yml)

An AI application in .NET 11 that shows how to use a language model responsibly, for two things that many organisations ask for:

- **Answer questions** from their own sources, with the source behind every answer (retrieval-augmented generation, RAG). Here the sources are Dutch laws.
- **Process documents:** turn an incoming mail into checked data that an employee approves. Here it is a request for information under the Woo, the Dutch open government act.

Everything runs on your own machine, also the language models. It uses public sources and made-up mails only.

![A question about a law with its answer and source, and then a mail with the proposal of the AI, which the employee approves](docs/images/demo.gif)

*Recorded with the small default model, on a machine without a GPU. The time that the model needs, up to about 40 seconds, is cut. The answer is not edited, so it has a wrong word: "verduidelijkt" (clarified) should be "verdaagd" (postponed).*

## The AI proposes, code checks, a person decides

| Risk | What the application does about it |
| --- | --- |
| The model makes something up | An answer without a valid citation is not shown, and the link comes from the database. That does not prove every sentence, so the source is always one click away. A value that is not literally in the mail is left out. |
| The model shows a document to the wrong person | The database query only searches what the user may read, so the model never gets the rest. |
| The model decides about a person | An employee approves or rejects every request. A log keeps who decided what. |
| The model calculates wrong | Code calculates the legal deadline. |
| Data leaves the organisation | Models, database and login run locally, unless you connect an AI application that uses the cloud. Questions and mails are not in logs or traces. |
| Personal data is kept too long | A request is deleted a fixed period after the review. |

## How good is it?

Fixed test sets measure every change. These are the scores of the small default model (`gemma4:e2b`), which needs no GPU:

| Test | Score |
| --- | --- |
| Search finds every article that is needed | 14 of 17 questions |
| Answer completely right | 12 of 20 questions |
| Says "I do not know" when the laws have no answer | 3 of 3 questions |
| Mail read without anything to correct | 16 of 25 mails |

**So it is not good enough to use for real yet.** It also followed, at least in part, the hidden instruction in all three test mails that have one. A larger model is measured next. See the [evals](docs/evals/README.md) and all [limitations](docs/limitations.md).

## How it works

```mermaid
flowchart LR
    subgraph Import
        bwb[Open data of<br/>wetten.overheid.nl] --> chunk[Split per article] --> embed[Embed]
    end
    subgraph Answer
        question[Question] --> search[Five closest articles<br/>that the user may read] --> model[Language model] --> check{Valid<br/>citation?}
        check -- yes --> answer[Answer with sources]
        check -- no --> unknown[I do not know]
    end
    embed --> db[(PostgreSQL<br/>pgvector)] --> search
```

Clean Architecture with a rich domain model, minimal APIs, Blazor, Entity Framework Core, PostgreSQL with pgvector, Ollama, Keycloak, OpenTelemetry and Aspire. An MCP server lets AI applications such as Claude Code search the same sources.

- [How it works](docs/how-it-works.md): importing, answering, reading mail, and the projects
- [Design decisions](docs/adr): what was chosen, why, and what the alternative was
- [Glossary](docs/glossary.md): the AI terms in plain words

## Getting started

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and Docker.

```bash
dotnet run --project src/DutchGovRag.AppHost
```

The first start downloads the language models (about 5.8 GB). The console shows the address of the Aspire dashboard, with the logs and traces. Then import a law, here the Wet open overheid. That takes about half a minute on a CPU:

```bash
TOKEN=$(dotnet run --project evals/DutchGovRag.Evals -- token)
curl -X PUT http://localhost:5080/laws/BWBR0045754 -H "Authorization: Bearer $TOKEN"
```

Open `http://localhost:5090`, log in as `jurist` with password `demo`, and ask *"Binnen hoeveel tijd moet de overheid op mijn Woo-verzoek beslissen?"* Or open *Woo-verzoeken* and submit a [made-up mail](samples/mail).

No .NET? [Run it on another host](docs/run-on-another-host.md) only needs Docker. [Use it](docs/use-it.md) explains the rest: a GPU or a larger model, the API, access per document, reviewing a request, and connecting an AI application.

## Tests

```bash
dotnet test --solution DutchGovRag.slnx --treenode-filter "/*/*/*/*[Category!=Live]"
```

Docker must be running: the tests start their own PostgreSQL and Keycloak. Without the filter, they also check the real open data repository. CI runs the tests on every pull request, and those on the open data every week.

## Roadmap

Works now: answers with sources, access per document, reading and reviewing Woo requests, login, telemetry, an MCP server, and evals.

Before version 1.0:

- [ ] Measure a larger model on a GPU with the same test sets
- [ ] Measure how often a hidden instruction in a document or mail works (prompt injection), and add protection where it is needed
- [x] Prove that it is easy to move: a [test](docs/run-on-another-host.md#back-it-up-and-move-it) starts the same containers on another host, and search finds the same

After that, perhaps a comparison with Microsoft Foundry. Left out on purpose, to keep this small: attachments, other kinds of mail, and checking every sentence of an answer against its source.

## License

[MIT](LICENSE)
