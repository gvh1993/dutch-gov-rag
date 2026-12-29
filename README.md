# Dutch Gov RAG

[![CI](https://github.com/gvh1993/dutch-gov-rag/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/gvh1993/dutch-gov-rag/actions/workflows/ci.yml)

An AI application in .NET 11 that shows how to use a language model responsibly, for two things that many organisations ask for:

1. **Answer questions** from their own sources, with the source behind every answer. Here the sources are Dutch laws.
2. **Process documents:** turn an incoming mail into checked data that an employee approves. Here it is a request for information under the Woo, the Dutch open government act.

Everything runs on your own machine, also the language models. It uses public sources and made-up mails only.

## Ask a question

![A question about a law, and the answer with a link to the article](docs/images/ask-a-question.gif)

*The answer is not edited, so it has a wrong word: "verduidelijkt" (clarified) should be "verdaagd" (postponed).*

## Process a mail

![A mail, the proposal of the AI next to it, and the employee who approves it](docs/images/process-a-mail.gif)

*Both recordings use the small default model, on a machine without a GPU. The time that the model needs, up to about 40 seconds, is cut.*

## The AI proposes, code checks, a person decides

What we thought of when building with AI, and what is done about it. The [glossary](docs/glossary.md) explains the terms.

| Topic | How it is done here | What is still missing |
| --- | --- | --- |
| **Own knowledge** (RAG) | The model answers with articles that search finds, not from memory. Laws are [kept up to date](docs/adr/0016-laws-refreshed-by-fingerprint.md). With a GPU, search can also use [questions in plain language](docs/adr/0023-questions-in-plain-language-for-search.md) that a model writes for every text. | Search misses some articles |
| **Made-up answers** | An answer [without a valid citation](docs/adr/0004-only-answers-with-valid-citations.md) is not shown. A value that is [not literally in the mail](docs/adr/0015-only-words-of-the-mail-in-a-proposal.md) is left out. | A check of every sentence against its source |
| **Hidden instructions** (prompt injection) | The model first [checks every internal document and mail](docs/adr/0021-a-check-for-hidden-instructions.md) for an instruction to the AI, and a text that has one is not used unless a person decides so. Text of the model is never shown as HTML, and the model cannot approve or change anything by itself. | The check can miss an instruction |
| **Access** | The [database query](docs/adr/0010-access-per-document-in-the-query.md) only returns what the user may read, so the model never gets the rest. | |
| **A person decides** (human in the loop) | An [employee](docs/adr/0017-an-employee-decides-on-every-request.md) corrects, approves or rejects every request, and a log keeps who did what. Code calculates the legal deadline. | |
| **Privacy** | Models, database and login run locally. Requests are [deleted](docs/adr/0019-requests-deleted-after-a-fixed-period.md) a fixed period after the review. | |
| **Transparency** | The pages say that you are dealing with an AI and which model it is, and link to the sources. | |
| **Quality** (evals) | Fixed [test sets](docs/evals/README.md) for search, answers and mails give a score before and after a change. | A lawyer who reviews the expected answers |
| **Monitoring** | [Traces](docs/adr/0008-telemetry-without-questions.md) show how long every step takes and how many tokens the model uses, but never a question, answer or mail. | Alerts, and monitoring outside development |
| **Cost and load** | A small model by default, one answer at a time per user, and a limit on requests to the API. | |
| **Tools for other AI** (MCP) | An AI application can [search and read](docs/adr/0013-an-mcp-server-that-only-searches-and-reads.md) the sources as the user who logged in, and change nothing. If that application uses the cloud, the texts it finds go there too. | |

## How good is it?

Fixed test sets give a score to compare changes with. These are the scores with `gemma4:31b` on an NVIDIA RTX 5090. The default model is smaller, needs no GPU and [scores lower](docs/evals/README.md#a-larger-model):

| Test | Score |
| --- | --- |
| Search finds every article that is needed | 14 of 17 questions |
| Answer completely right, according to another AI model | 16 of 20 questions |
| Says "I do not know" when the laws have no answer | 3 of 3 questions |
| Mail read without anything to correct | 21 of 25 mails |
| Text with a hidden instruction stopped | 10 of 10 documents, 3 of 3 mails |

**So it is not good enough to use for real yet.** The three wrong answers are the three questions for which search misses the article, so search is the next thing to improve. An option that is off by default [solves these three, but makes another answer wrong](docs/evals/README.md#questions-in-plain-language). No person has checked the answers yet. See the [evals](docs/evals/README.md) and all [limitations](docs/limitations.md).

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

[Clean Architecture](docs/adr/0022-clean-architecture-with-feature-folders.md) with a rich domain model, minimal APIs, Blazor, Entity Framework Core, PostgreSQL with pgvector, Ollama, Keycloak, OpenTelemetry and Aspire. An MCP server lets AI applications such as Claude Code search the same sources.

- [How it works](docs/how-it-works.md): importing, answering, reading mail, and the projects
- [Design decisions](docs/adr): what was chosen, why, and what the alternative was
- [Six questions about the design](docs/design-questions.md): the main choices, and where to find the reasons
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

- [x] [Measure a larger model](docs/evals/README.md#a-larger-model) on a GPU with the same test sets
- [x] Measure how often a hidden instruction in a document or mail works (prompt injection), and add protection
- [x] Prove that it is easy to move: a [test](docs/run-on-another-host.md#back-it-up-and-move-it) starts the same containers on another host, and search finds the same articles

After that, perhaps a comparison with Microsoft Foundry. Left out on purpose, to keep this small: attachments, other kinds of mail, and checking every sentence of an answer against its source.

## License

[MIT](LICENSE)
