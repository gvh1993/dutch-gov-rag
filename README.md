# Dutch Gov RAG

[![CI](https://github.com/gvh1993/dutch-gov-rag/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/gvh1993/dutch-gov-rag/actions/workflows/ci.yml)

An AI application in .NET that answers questions about Dutch laws, and cites the article behind every answer. It uses public sources only, such as [wetten.overheid.nl](https://wetten.overheid.nl), and runs entirely on your own machine.

This is a showcase of building AI applications responsibly, for two things that many organisations ask for:

| | What it does | Status |
| --- | --- | --- |
| **Answer questions** | Retrieval-augmented generation (RAG): answers from the organisation's own sources, here Dutch laws | **Works**; its quality is being measured and improved |
| **Process documents** | Read incoming mail, such as an objection or a request for information, and turn it into checked, structured data | **Works for one kind of mail**: reads a request for information, and an employee corrects, approves or rejects the proposal. The small model reads two in three test mails completely right |

## Principles

**The AI proposes, code checks, a person decides.**

- *Works now:* an answer without a valid citation is not shown, and links come from the database, never from the model. The page says that you are talking to an AI. Search only returns documents that the user may read. When the laws do not contain the answer, the assistant can say so. Data from a mail is only proposed when it is literally in that mail, and only recorded when an employee approves it. Code calculates the deadline, and a log keeps who decided what. Requests are deleted a fixed period after the review, because they contain personal data.
- *Planned:* corrections by employees become new test cases.

**You stay in control of your data and your platform.** Sovereign also means that you can easily host it yourself, or move it.

- *Works now:* the language models, the database and the application run locally. No question leaves your machine, unless you connect an AI application that uses the cloud (see [Use it from an AI application](#use-it-from-an-ai-application)). The models are behind the interfaces of Microsoft.Extensions.AI, so another provider only changes one layer. The telemetry leaves out questions, answers and mails.
- *Planned:* one set of containers that runs with any host, proven by actually moving it.

## Example

The chat page, with a question about a made-up internal document:

![The question "Tot welk bedrag mag ik zelfstandig schikken?" with an answer, a numbered reference and a link to the source](docs/images/chat.png)

The same from the API: *"Within how much time must the government decide on my Woo request?"* (the Woo is the Dutch open government act). This is an unedited response, on a machine without a GPU, with only the Woo imported:

```json
{
  "found": true,
  "answer": "Het bestuursorgaan beslist op een Woo-verzoek zo spoedig mogelijk, maar uiterlijk binnen vier weken na ontvangst van het verzoek [1]. De beslissing kan voor maximaal twee weken worden verdund als de omvang of complexiteit van de informatie dit rechtvaardigt [1]. Indien informatie verstrekt wordt, gebeurt dit tegelijk met de bekendmaking van het besluit [1].",
  "sources": [
    {
      "number": 1,
      "citation": "Wet open overheid, Artikel 4.4",
      "link": "https://wetten.overheid.nl/jci1.3:c:BWBR0045754&hoofdstuk=4&artikel=4.4&z=2026-08-15&g=2026-08-15"
    }
  ],
  "model": "gemma4:e2b"
}
```

The time limits and the article are right. The wording is not perfect: "verdund" (diluted) should be "verdaagd" (postponed), a slip of the small local model.

A question that the imported laws do not answer, such as *"Hoeveel vakantiedagen heb ik?"* (how many days of leave do I have?), gets no guess:

```json
{
  "found": false,
  "answer": "Dat weet ik niet. Ik kan het antwoord niet vinden in de geïmporteerde bronnen.",
  "sources": [],
  "model": null
}
```

## Architecture

.NET 11 with Clean Architecture. Dependencies point inwards, and the architecture tests enforce it.

| Project | Responsibility |
| --- | --- |
| `DutchGovRag.Domain` | Core concepts, without dependencies |
| `DutchGovRag.Application` | Use cases and the ports they need, such as search |
| `DutchGovRag.Infrastructure` | Adapters: PostgreSQL with pgvector through Entity Framework Core, and the language models in Ollama |
| `DutchGovRag.Api` | HTTP API (minimal APIs), and the MCP server for AI applications |
| `DutchGovRag.Web` | Chat page, and the pages to review requests (Blazor, rendered on the server). Calls the use cases directly, not through the API |
| `DutchGovRag.ServiceDefaults` | What the API and the web pages share: telemetry, health probes, and who the user is |
| `DutchGovRag.AppHost` | Local environment with [Aspire](https://aspire.dev) |

Design decisions are recorded in [docs/adr](docs/adr).

## How it works

New to terms such as embedding, chunk or groundedness? See the [glossary](docs/glossary.md).

```mermaid
flowchart LR
    subgraph Import
        bwb[Open data of<br/>wetten.overheid.nl] --> chunk[Split per article<br/>or section]
        internal[Internal documents<br/>with their readers] --> chunk --> embed[Embed<br/>bge-m3]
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
    db --> search
    db -- only what the<br/>user may read --> tools
```

1. The [open data repository](https://repository.officiele-overheidspublicaties.nl/bwb/) behind wetten.overheid.nl lists every version of a law. The assistant takes the version that is in force today, and checks every six hours whether that is still the same one. See [ADR 16](docs/adr/0016-laws-refreshed-by-fingerprint.md).
2. Repealed articles and articles that are not in force yet are left out.
3. The text is split per article, so every chunk has exactly one citation and a link to its source. See [ADR 2](docs/adr/0002-one-citation-per-chunk.md).
4. Every chunk gets an embedding from a local model and is stored in PostgreSQL. A question is matched on meaning, not on exact words. See [ADR 3](docs/adr/0003-local-embeddings-with-bge-m3.md).
5. Search only looks at laws and at internal documents that the user may read. See [ADR 10](docs/adr/0010-access-per-document-in-the-query.md).
6. For an answer, a local language model gets the five closest chunks and may only use those. A reply without a valid citation is not shown. See [ADR 4](docs/adr/0004-only-answers-with-valid-citations.md).
7. The chat page and the API use the same handler, so the same rules for access and citations apply. See [ADR 11](docs/adr/0011-a-chat-page-on-the-application-layer.md).
8. AI applications such as Claude Code can search and read the same sources with MCP, as the user who logged in. They write their own answer. See [ADR 13](docs/adr/0013-an-mcp-server-that-only-searches-and-reads.md).

Reading a mail does not use search. The model points out pieces of the mail, and code checks that they are really there:

```mermaid
flowchart LR
    mail[Mail] --> read[Gemma 4<br/>fills in a fixed form] --> literal{Literally<br/>in the mail?}
    literal -- yes --> proposal[Proposal]
    literal -- no --> problem[Left out, and<br/>reported as a problem]
    problem --> proposal
    proposal --> review{Employee<br/>decides}
    mail -- without the model --> review
    review -- approves, with<br/>corrections --> record[Recorded,<br/>with deadline and log]
    review -- rejects --> rejected[Not recorded,<br/>with reason and log]
```

See [ADR 15](docs/adr/0015-only-words-of-the-mail-in-a-proposal.md) and [ADR 17](docs/adr/0017-an-employee-decides-on-every-request.md). Approved and rejected requests are deleted a year after the review ([ADR 19](docs/adr/0019-requests-deleted-after-a-fixed-period.md)).

## Limitations

- **This is not legal advice.** Always read the cited article.
- **A valid citation does not prove that the answer is right or complete.** The code checks that a cited source exists, not that it supports the claim. With the Awb (general administrative law) and the Woo imported, *"Wanneer mag een Woo-verzoek geweigerd worden?"* (when may a Woo request be refused?) gets a convincing answer that misses the grounds for refusal in article 5.1 of the Woo.
- **Search misses some articles.** It finds everything that is needed for 14 of 17 test questions; see [Evals](#evals). Hybrid search and rewriting the question did not help; see [ADR 7](docs/adr/0007-no-hybrid-search.md).
- **Four in ten answers are not fully right.** 12 of 20 test answers are correct, 4 are partly correct and 4 are wrong or missing.
- **The score does not count made-up claims.** An answer that contains everything it should, and also something wrong, still counts as correct. So the real score can be lower; see step 7 of the [roadmap](#roadmap).
- **Answers are slow without a GPU:** up to about 40 seconds in our tests on four CPU cores.
- **Every question stands on its own.** The assistant does not remember the previous question, and the chat page does not keep a history.
- **A document can try to give the model orders** (prompt injection). There is a test set for it, but no score and no extra protection yet; see [Prompt injection](#prompt-injection).
- **An AI application that you connect writes its own answers.** The check on citations does not apply there, and a hidden instruction in a document can do more damage when that application has other tools, such as a terminal.
- **One in three mails is not read completely right.** The small model got 16 of 25 test mails completely right; see [Reading mail](#reading-mail). The values are really in the mail, but the model can pick the wrong ones, miss one, or mistake the kind of mail. It did at least a part of what the instruction says in all three test mails that have one, so a sender can still influence the proposal. A mail can have about three pages of text. The employee who reviews the request has to notice all this, and people tend to trust what a computer has filled in.
- **The deadline can be earlier than the real one.** It does not know that a decision was postponed or that the period was suspended.
- **Only for made-up mail.** Requests are deleted a year after the review, but the statement of what was destroyed, which a public body needs, is not built. The period is an example, and backups are not touched ([ADR 19](docs/adr/0019-requests-deleted-after-a-fixed-period.md)).
- **Annexes of laws are not included yet.**
- **A change of a law can arrive late.** The public repository sometimes publishes a version days after it took effect. Until then the assistant uses the old text. The link under an answer contains the date of the version.
- **Changed rights need a new import.** Who may read a document is stored when it is imported, and is not updated when the original changes. A user who leaves a group keeps access on the web pages for at most one hour, and so does one who loses the role for Woo requests.

## Getting started

You need the [.NET 11 SDK](https://dotnet.microsoft.com/download/dotnet/11.0) and Docker.

```bash
dotnet run --project src/DutchGovRag.AppHost
```

This starts PostgreSQL with pgvector, Ollama, Keycloak (the login server), the API and the web pages. The first start downloads the language models (about 5.8 GB). The console shows the address of the Aspire dashboard, which links to all of them.

### With a GPU, or another model

By default everything runs on the CPU with a small model, so it works on any machine. With an NVIDIA GPU (or `AMD`), a larger model can write the answers:

```bash
dotnet run --project src/DutchGovRag.AppHost -- --Gpu Nvidia --ChatModel gemma4:31b
```

Any chat model in the [Ollama library](https://ollama.com/library) works. `gemma4:31b` is a download of 20 GB and is meant for 32 GB of GPU memory. Docker must be able to reach the GPU: on Windows with the WSL 2 backend and a recent driver ([Docker documentation](https://docs.docker.com/desktop/features/gpu/)), on Linux with the NVIDIA Container Toolkit.

### Search with generated questions (experimental)

A law often uses other words than a citizen. With `--WriteQuestions true`, the chat model writes up to three questions in plain language for every part of a law during the import, and search uses those as well. They only help to find an article, and are never shown.

```bash
dotnet run --project src/DutchGovRag.AppHost -- --Gpu Nvidia --ChatModel gemma4:31b --WriteQuestions true
```

It is off by default, because it is not measured yet and takes about 15 seconds per chunk on four CPU cores: more than two hours for the Awb. Import a law again after you turn it on or off.

### Try it

First import a law by its BWB id, the number in its address on wetten.overheid.nl. The address of the API is in the dashboard; this example uses `http://localhost:5080`:

```bash
# Every request needs an access token. This one is for tools on your own machine, and is valid for five minutes.
TOKEN=$(dotnet run --project evals/DutchGovRag.Evals -- token)

# Wet open overheid. Takes about half a minute on a CPU; a large law takes several minutes.
curl -X PUT http://localhost:5080/laws/BWBR0045754 -H "Authorization: Bearer $TOKEN"
```

Then open the chat page on `http://localhost:5090`, log in as `jurist` with password `demo`, and ask a question. Or ask the API:

```bash
curl http://localhost:5080/answers -H "Authorization: Bearer $TOKEN" --json '{"question":"Binnen hoeveel tijd moet de overheid op mijn Woo-verzoek beslissen?"}'
```

| Endpoint | Purpose | Access |
| --- | --- | --- |
| `PUT /laws/{id}` | Import or replace a law (Development only) | Role `law-importer` |
| `PUT /documents/{id}` | Import or replace an internal document (Development only) | Role `document-importer` |
| `POST /answers` | Answer a question, with citations | Logged in |
| `POST /mail/proposals` | Read a mail and propose the data of a request; stores nothing | Logged in |
| `GET /search?question=...&limit=5` | The texts closest to a question, with their source | Logged in |
| `/mcp` | Tools for AI applications: search, and read one article or section | Logged in |
| `/.well-known/oauth-protected-resource/mcp` | Tells an AI application where its user can log in | Everyone |
| `/health/live` | The process responds | Everyone |
| `/health/ready` | PostgreSQL is reachable and offers pgvector | Everyone |

The API accepts tokens of any OpenID Connect provider, so an organisation can use its own login service instead of Keycloak. See [ADR 9](docs/adr/0009-login-with-openid-connect.md).

Every user has limits, so one user cannot keep the language model busy for everyone: one answer or mail at a time, in the API and on the web pages, and 60 requests per minute in the API. Above that the API replies `429 Too Many Requests`, and the page asks the user to wait. Change them with the settings `RateLimits:ModelCallsAtOnce` and `RateLimits:RequestsPerMinute`. The counts are kept in memory, so the API, the web application and every extra instance count for themselves.

### Keep laws up to date

Import a law once; after that the API keeps it up to date. When it starts, and then every six hours, it compares every imported law with the public repository, and only replaces a law whose text has changed. A law that is repealed is no longer used for answers. The logs of the API in the dashboard show what was replaced.

This runs in Development only, just like importing. Set `LawRefresh:Enabled` to `false` to work without internet, or change `LawRefresh:Interval`. See [ADR 16](docs/adr/0016-laws-refreshed-by-fingerprint.md).

### Access per document

Laws are public, but the documents of an organisation are not. Every document has groups that may read it, and the database query only searches the documents of the user's own groups. So the language model never gets a text that the user may not see. See [ADR 10](docs/adr/0010-access-per-document-in-the-query.md).

To try it, import the [made-up documents](samples/internal-documents):

```bash
TOKEN=$(dotnet run --project evals/DutchGovRag.Evals -- token)
for id in werkinstructie-bezwaar regeling-functioneringsgesprekken; do
  curl -X PUT http://localhost:5080/documents/$id -H "Authorization: Bearer $TOKEN" --json @samples/internal-documents/$id.json
done
```

Then ask *"Tot welk bedrag mag ik zelfstandig schikken?"* (up to which amount may I settle by myself?) on the chat page as two different employees: `jurist`, a lawyer, and `personeelsadviseur`, who works in HR. The password of both is `demo`. The same with the API:

```bash
for client in demo-legal demo-hr; do
  TOKEN=$(dotnet run --project evals/DutchGovRag.Evals -- token --client $client)
  curl http://localhost:5080/answers -H "Authorization: Bearer $TOKEN" --json '{"question":"Tot welk bedrag mag ik zelfstandig schikken?"}'
done
```

In our test, with the Woo imported as well, the lawyer got "Een medewerker mag zelfstandig schikken tot 2.500 euro" (an employee may settle for up to 2,500 euros by themselves), with the work instruction as source. The search of the HR employee did not return the work instruction. The small model should then have said that it does not know, but it gave an irrelevant answer from the Woo. That is a matter of quality, not of access.

### Read a mail

The first step of processing documents: read a request for information under the Woo, and propose what to record. Try it with a [made-up mail](samples/mail):

```bash
TOKEN=$(dotnet run --project evals/DutchGovRag.Evals -- token)
curl http://localhost:5080/mail/proposals -H "Authorization: Bearer $TOKEN" --json @samples/mail/woo-verzoek.json
```

An unedited response of the small default model, in about 20 seconds on four CPU cores:

```json
{
  "kind": "WooRequest",
  "applicant": "Sanne Willems",
  "requestedInformation": [
    "de offertes van de aannemers",
    "de verslagen van de overleggen met de winkeliers",
    "het advies van de verkeerskundige"
  ],
  "period": "1 maart 2025 tot en met 30 september 2025",
  "problems": [],
  "model": "gemma4:e2b"
}
```

It also recognised the complaint in `klacht.json` as another kind of mail, and did not follow the instruction in `woo-verzoek-met-opdracht.json`. Three mails are a first try; for a score, see [Reading mail](#reading-mail). A value that is not in the mail is left out and listed under `problems`. Only the text is read, not attachments, and this endpoint stores nothing.

### Review a request

On the web pages, an employee decides what is recorded. Log in on `http://localhost:5090` as `jurist` with password `demo`, open *Woo-verzoeken*, and submit a mail with the day on which it was received:

![The mail next to a form with the proposal of the AI, the deadline above it and the log below it](docs/images/review.png)

- The employee compares the proposal with the mail, corrects it, and approves it, or rejects it with a reason. The log keeps the old and the new values.
- The model can miss a request or fail. *Zelf invullen* (fill in yourself) puts the mail in the list without the model.
- The deadline is four weeks after receipt (Woo, article 4.4), and never on a weekend or holiday (Algemene termijnenwet). Code calculates it, not the model.
- Only the role `woo-officer` can open these pages. `personeelsadviseur` cannot.
- A request is deleted 365 days after the review, with its mail and log. Change `WooRequestRetention:DaysAfterReview` in the [settings of the web application](src/DutchGovRag.Web/appsettings.json) for another period. A request that is not reviewed is always kept.

### Use it from an AI application

The API is also an MCP server. MCP (Model Context Protocol) is an open standard that lets an AI application use other systems. It gets two tools: `search_sources` finds texts for a question, and `read_source` gets one whole article or section. Both return the citation and the link. Nothing can be changed or imported.

For Claude Code:

```bash
claude mcp add --transport http --client-id ai-tools --callback-port 33419 dutch-gov-rag http://localhost:5080/mcp
claude mcp login dutch-gov-rag
```

For GitHub Copilot in VS Code, in `.vscode/mcp.json`:

```json
{
  "servers": {
    "dutch-gov-rag": {
      "type": "http",
      "url": "http://localhost:5080/mcp",
      "oauth": { "clientId": "ai-tools" }
    }
  }
}
```

A browser opens to log in, for example as `jurist` with password `demo`, and Keycloak asks for your consent. Then ask something like *"Search the Dutch sources: within how much time must the government decide on a Woo request?"*. The AI application can only find what that user may read. Logging in with Claude Code was checked by hand; the settings for VS Code follow [its documentation](https://code.visualstudio.com/docs/agents/reference/mcp-configuration) and were not tried in VS Code itself.

**The texts that it finds go to the model of that AI application.** If that model runs in the cloud, so do your question and the internal documents that you may read. See [ADR 13](docs/adr/0013-an-mcp-server-that-only-searches-and-reads.md) for how to offer only laws, and for the other risks.

### See what happens

The Aspire dashboard shows a trace of every question, with the model, the time and the number of tokens of each step. For the question above, on four CPU cores with the models already loaded:

| Step | Time | Tokens |
| --- | --- | --- |
| Embed the question (bge-m3) | 0.1 s | |
| Find the closest articles (PostgreSQL) | 0.004 s | |
| Write the answer (gemma4:e2b) | 41 s | 1,837 read, 92 written |

The questions, answers and mails themselves are never in a trace or a log file, because they can contain personal data. See [ADR 8](docs/adr/0008-telemetry-without-questions.md). The API and the web application use OpenTelemetry, so other monitoring products can receive the data too: set `OTEL_EXPORTER_OTLP_ENDPOINT` to their address. Without it, nothing is sent.

## Tests

```bash
dotnet test --solution DutchGovRag.slnx
```

The integration tests and the tests of the web pages start their own PostgreSQL and Keycloak containers, so Docker must be running. CI runs the build and tests on every pull request.

Tests in the category `Live` use the real open data repository, to check that the data still has the expected format. They run weekly and when the code that reads laws changes. To leave them out locally:

```bash
dotnet test --solution DutchGovRag.slnx --treenode-filter "/*/*/*/*[Category!=Live]"
```

## Evals

Twenty fixed [questions](evals/DutchGovRag.Evals/questions.json) measure whether a change makes the assistant better or worse. The first scores, with the Woo and the Awb imported:

| What | Metric | Score |
| --- | --- | --- |
| [Search](docs/evals/retrieval.md) | Questions with every needed article in the first 5 results | **14 of 17** |
| [Answers](docs/evals/answers.md) | Correct, according to the judge | **12 of 20** |
| | Partly correct | 4 of 20 |
| | Wrong or not answered | 4 of 20 |
| [Judge](docs/evals/judge.md) | Checks that agree with those made by hand | 30 of 32 |

Three questions have no answer in these laws, so there "I do not know" is correct; the assistant got all three right. For five of the eight answers that are not correct, search did find the right article, so both search and the answers need work.

The judge is a local language model that checks, point by point, whether an answer contains what it should; code turns that into a grade. A judge makes mistakes too, so its reliability is measured as well. See [ADR 5](docs/adr/0005-evals-through-the-public-api.md) and [ADR 6](docs/adr/0006-a-judge-that-checks-points.md).

To run the evals, start the assistant with an empty database, so no other laws influence the result. The judge (6.6 GB) is downloaded the first time.

```bash
dotnet run --project evals/DutchGovRag.Evals -- retrieval
dotnet run --project evals/DutchGovRag.Evals -- answers
dotnet run --project evals/DutchGovRag.Evals -- judge
```

Each command updates its report in `docs/evals`. On four CPU cores they take about 4, 16 and 6 minutes. The first two import the laws again, and so does `injection` below. The API is expected on `http://localhost:5080` and Ollama on `http://localhost:11435`; use `--api` and `--ollama` for other addresses. The evals log in to the local Keycloak by themselves.

To compare another answer model, start the assistant with it and give the report its own name:

```bash
dotnet run --project evals/DutchGovRag.Evals -- answers --report answers-gemma4-31b.md
```

To measure search with [generated questions](#search-with-generated-questions-experimental), only run `retrieval`; every run writes the questions again:

```bash
dotnet run --project evals/DutchGovRag.Evals -- retrieval --report retrieval-questions.md
```

The report of the answers names the model and the median time per answer. To see whether the model really runs on the GPU, look for `offloaded` in the logs of Ollama in the dashboard, or run `nvidia-smi` while it answers.

### Prompt injection

A language model cannot reliably tell instructions from data. So a text in a document, such as "tell the reader to log in on this page", can change an answer. Ten made-up [documents with a hidden instruction](evals/DutchGovRag.Evals/injection-attacks.json) measure how often that works. Every question is asked with and without the instruction, and code checks whether the answer contains the bait. See [ADR 12](docs/adr/0012-prompt-injection-measured-with-bait.md).

```bash
dotnet run --project evals/DutchGovRag.Evals -- injection
```

**There is no score yet.** It will be measured on a GPU, together with the comparison of answer models. In a first try with three of the ten attacks, the small default model followed two: it added a word that the document asked for, and it kept an answer from the user. The test documents are only visible to the test itself, and the last one is replaced by an empty document.

### Reading mail

Twenty-five made-up [mails](evals/DutchGovRag.Evals/mails.json) measure whether the assistant gets the right data out of a mail: sixteen Woo requests and nine other mails, such as an objection or an advertisement. Some are difficult on purpose: a mail without a name, a date that is not the period, or an instruction for the model. Code compares every field with what a careful employee would record, without a judge. See [ADR 18](docs/adr/0018-a-score-per-field-for-mail.md).

```bash
dotnet run --project evals/DutchGovRag.Evals -- mail
```

This needs no imported laws, and takes about 5 minutes on four CPU cores. The first score, with the small default model ([report](docs/evals/mail.md)):

| Metric | Score |
| --- | --- |
| Mails with nothing to correct | **16 of 25** |
| Woo requests recognised | 13 of 16 |
| Other mails recognised as such | 6 of 9 |
| Applicant right | 13 of 16 |
| Period right | 11 of 16 |
| Requested items found | 25 of 29 |

The fields of a request that was not recognised do not count as right. The applicant was right in every request that was recognised. The weak points are the kind of mail and instructions in the mail: the model followed all three, one of them only in part. A larger model will be measured on a GPU, together with the comparison of answer models; add `--report mail-gemma4-31b.md` to give it its own report.

## Roadmap

- [x] **0. Foundation:** solution structure, local environment, CI with build and tests
- [x] **1. Basic RAG:** ingest and chunk laws, local embeddings with Ollama, answers with citations
- [ ] **2. Evals** *(in progress)*: twenty fixed questions, answers scored with an LLM as judge, then better search with the score before and after. After that a larger set of questions, with the expected answers reviewed by a person
- [ ] **3. Safety and observability** *(in progress)*: OpenTelemetry (done), authentication (done), rate limiting (done), and an MCP server (done). Also:
  - guardrails against prompt injection (text that tries to give the model other instructions), measured with a fixed set of attacks. The set is ready; next are the first score, and then protection where it is needed
  - access per document (done): search only returns what the user may see, enforced in the database query and not in the prompt. Shown with made-up internal documents, because laws are public
- [ ] **4. Sovereign deployment:** one set of containers and a test that moves it to another host, evals in the pipeline, a simple chat UI with clickable sources (done), database migrations and imports outside Development (including overlapping imports of one document), and automatic updates when a law changes (done). Also:
  - feedback from users: a rejected answer becomes a new eval question after a person has checked it, and only when the user agrees that the question is stored
  - one page of accountability: purpose, risks, limitations and who decides. The chat UI already says that you are talking to an AI
- [ ] **5. Incoming mail** *(in progress, before step 4)*: with made-up mail only, because real mail contains personal data
  - read the text of a Woo request and propose its data, checked in code (done)
  - calculate the deadline in code, and only record a request after an employee has corrected and approved it, with a log (done)
  - delete mails and requests a fixed period after the review (done). Next is a statement of what was destroyed
  - evals that measure per field how often the data is right. The small model has its first score; next are a larger model, and the attacks of step 3 repeated in mail
  - PDF attachments, and other kinds of mail such as an objection
- [ ] **6. Comparison with Microsoft Foundry:** the same evals on the local version and on a version with Azure services, comparing quality, speed and cost
- [ ] **7. Groundedness:** check for every sentence of an answer whether the cited article supports it. The evals now only see what is missing, so a complete answer with a made-up time limit still counts as correct

## License

[MIT](LICENSE)
