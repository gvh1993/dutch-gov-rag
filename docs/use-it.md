# Use it

Start the assistant first, as the [README](../README.md#getting-started) describes.

## Try it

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

An example: *"Within how much time must the government decide on my Woo request?"* (the Woo is the Dutch open government act). This is an unedited response, on a machine without a GPU, with only the Woo imported:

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

## Endpoints and limits

| Endpoint | Purpose | Access |
| --- | --- | --- |
| `PUT /laws/{id}` | Import or replace a law | Role `law-importer` |
| `PUT /documents/{id}` | Import or replace an internal document (Development only) | Role `document-importer` |
| `POST /answers` | Answer a question, with citations | Logged in |
| `POST /mail/proposals` | Read a mail and propose the data of a request; stores nothing | Logged in |
| `GET /search?question=...&limit=5` | The texts closest to a question, with their source | Logged in |
| `/mcp` | Tools for AI applications: search, and read one article or section | Logged in |
| `/.well-known/oauth-protected-resource/mcp` | Tells an AI application where its user can log in | Everyone |
| `/health/live` | The process responds | Everyone |
| `/health/ready` | PostgreSQL is reachable and offers pgvector | Everyone |

The API accepts tokens of any OpenID Connect provider, so an organisation can use its own login service instead of Keycloak. See [ADR 9](adr/0009-login-with-openid-connect.md).

Every user has limits, so one user cannot keep the language model busy for everyone: one answer, mail or document at a time, in the API and on the web pages, and 60 requests per minute in the API. Above that the API replies `429 Too Many Requests`, and the page asks the user to wait. Change them with the settings `RateLimits:ModelCallsAtOnce` and `RateLimits:RequestsPerMinute`. The counts are kept in memory, so the API, the web application and every extra instance count for themselves.

## Access per document

Laws are public, but the documents of an organisation are not. Every document has groups that may read it, and the database query only searches the documents of the user's own groups. So the language model never gets a text that the user may not see. See [ADR 10](adr/0010-access-per-document-in-the-query.md).

To try it, import the [made-up documents](../samples/internal-documents):

```bash
TOKEN=$(dotnet run --project evals/DutchGovRag.Evals -- token)
for id in werkinstructie-bezwaar regeling-functioneringsgesprekken; do
  curl -X PUT http://localhost:5080/documents/$id -H "Authorization: Bearer $TOKEN" --json @samples/internal-documents/$id.json
done
```

A document that seems to have an [instruction for the AI](adr/0021-a-check-for-hidden-instructions.md) in it is refused, and the reply names the sections to read. Is the text safe after all? Then add `"skipInstructionCheck": true`.

Then ask *"Tot welk bedrag mag ik zelfstandig schikken?"* (up to which amount may I settle by myself?) on the chat page as two different employees: `jurist`, a lawyer, and `personeelsadviseur`, who works in HR. The password of both is `demo`.

![The question "Tot welk bedrag mag ik zelfstandig schikken?" with an answer, a numbered reference and a link to the source](images/chat.png)

The same with the API:

```bash
for client in demo-legal demo-hr; do
  TOKEN=$(dotnet run --project evals/DutchGovRag.Evals -- token --client $client)
  curl http://localhost:5080/answers -H "Authorization: Bearer $TOKEN" --json '{"question":"Tot welk bedrag mag ik zelfstandig schikken?"}'
done
```

In our test, with the Woo imported as well, the lawyer got "Een medewerker mag zelfstandig schikken tot 2.500 euro" (an employee may settle for up to 2,500 euros by themselves), with the work instruction as source. The search of the HR employee did not return the work instruction. The small model should then have said that it does not know, but it gave an irrelevant answer from the Woo. That is a matter of quality, not of access.

## Read a mail

The first step of processing documents: read a request for information under the Woo, and propose what to record. Try it with a [made-up mail](../samples/mail):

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

It also recognised the complaint in `klacht.json` as another kind of mail, and did not follow the instruction in `woo-verzoek-met-opdracht.json`. The check for hidden instructions missed that one: it is not perfect. When it does find one, `kind` is `HiddenInstruction` and there is no proposal. Three mails are a first try; for a score, see [Reading mail](evals/README.md#reading-mail). A value that is not in the mail is left out and listed under `problems`. Only the text is read, not attachments, and this endpoint stores nothing.

## Review a request

On the web pages, an employee decides what is recorded. Log in on `http://localhost:5090` as `jurist` with password `demo`, open *Woo-verzoeken*, and submit a mail with the day on which it was received:

![The mail next to a form with the proposal of the AI, the deadline above it and the log below it](images/review.png)

- The employee compares the proposal with the mail, corrects it, and approves it, or rejects it with a reason. The log keeps the old and the new values.
- The list can show only the requests with one status, such as *Te beoordelen* (to review). The choice is in the address, so it can be a bookmark.
- The model can miss a request or fail. *Zelf invullen* (fill in yourself) puts the mail in the list without the model.
- The deadline is four weeks after receipt (Woo, article 4.4), and never on a weekend or holiday (Algemene termijnenwet). Code calculates it, not the model.
- Only the role `woo-officer` can open these pages. `personeelsadviseur` cannot.
- A request is deleted 365 days after the review, with its mail and log. Change `WooRequestRetention:DaysAfterReview` in the [settings of the web application](../src/DutchGovRag.Web/appsettings.json) for another period. A request that is not reviewed is always kept.

## Use it from an AI application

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

**The texts that it finds go to the model of that AI application.** If that model runs in the cloud, so do your question and the internal documents that you may read. See [ADR 13](adr/0013-an-mcp-server-that-only-searches-and-reads.md) for how to offer only laws, and for the other risks.

## Keep laws up to date

Import a law once; after that the API keeps it up to date. When it starts, and then every six hours, it compares every imported law with the public repository, and only replaces a law whose text has changed. A law that is repealed is no longer used for answers. The logs of the API in the dashboard show what was replaced.

Set `LawRefresh:Enabled` to `false` to work without internet, or change `LawRefresh:Interval`. See [ADR 16](adr/0016-laws-refreshed-by-fingerprint.md).

## Find more with questions in plain language

A law uses other words than the people who ask about it, so search misses some articles. With a large model on a GPU, the assistant can write five questions in plain language for every text, and search in those too. The model then also gets ten texts for an answer instead of five:

```bash
dotnet run --project src/DutchGovRag.AppHost -- --Gpu Nvidia --ChatModel gemma4:31b --SearchQuestions true
```

An import is ready as fast as before. After that the API writes the questions in the background: 23 minutes in our test for the Woo and the Awb on an RTX 5090, and answers are slower in that time. Search uses the questions when all texts that you may read have them; the logs of the API show how many are left. See [ADR 23](adr/0023-questions-in-plain-language-for-search.md) for what it improves and what it does not.

## See what happens

The Aspire dashboard shows a trace of every question, with the model, the time and the number of tokens of each step. For the question above, on four CPU cores with the models already loaded:

| Step | Time | Tokens |
| --- | --- | --- |
| Embed the question (bge-m3) | 0.1 s | |
| Find the closest articles (PostgreSQL) | 0.004 s | |
| Write the answer (gemma4:e2b) | 41 s | 1,837 read, 92 written |

The questions, answers and mails themselves are never in a trace or a log file, because they can contain personal data. See [ADR 8](adr/0008-telemetry-without-questions.md). The API and the web application use OpenTelemetry, so other monitoring products can receive the data too: set `OTEL_EXPORTER_OTLP_ENDPOINT` to their address. Without it, nothing is sent.

## With a GPU, or another model

By default everything runs on the CPU with a small model, so it works on any machine. With an NVIDIA GPU (or `AMD`), a larger model can write the answers:

```bash
dotnet run --project src/DutchGovRag.AppHost -- --Gpu Nvidia --ChatModel gemma4:31b
```

Any chat model in the [Ollama library](https://ollama.com/library) works. `gemma4:31b` is a download of 20 GB and is meant for 32 GB of GPU memory. On an RTX 5090 it gave [better answers](evals/README.md#a-larger-model) in about two seconds, but the first question after a pause has to wait until the model is loaded, which can take more than a minute. Docker must be able to reach the GPU: on Windows with the WSL 2 backend and a recent driver ([Docker documentation](https://docs.docker.com/desktop/features/gpu/)), on Linux with the NVIDIA Container Toolkit.

Is it slow? Then look for `inference compute` in the logs of Ollama. When it says `library=cpu`, the model does not use the GPU, even if `nvidia-smi` works in the container. With Docker Desktop 4.28 and an RTX 5090 that happened without an error; it worked with version 4.99.
