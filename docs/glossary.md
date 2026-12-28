# Glossary

The AI terms in this repository, in plain words, with the place where they are used.

## Models

| Term | Meaning | In this project |
| --- | --- | --- |
| **Language model** (LLM) | A model that writes text by predicting, again and again, what comes next. It can sound certain and still be wrong. | Gemma 4 writes the answers |
| **Token** | The unit that a language model reads and writes: a word or a piece of one. The number of tokens largely determines the time, and the price with a cloud provider. | One question reads about 1,800 tokens, mostly articles of laws |
| **Context window** | The number of tokens that a model can handle at once, for the prompt and the answer together. | Set to 8,192 |
| **Prompt** | Everything the model gets to read: the instructions, the sources and the question. | `AnswerPrompt` |
| **Temperature** | How much chance plays a role in choosing the next token. With 0 the model takes the most likely one. | 0, because an answer about a law should not be creative |
| **Hallucination** | A claim that the model makes up. It reads just as well as a true one. | The reason for the citation check |
| **Local model** | A model that runs on your own hardware, so no text goes to a provider. | All models, with Ollama |

## Reading documents

| Term | Meaning | In this project |
| --- | --- | --- |
| **Data extraction** | Getting fixed fields, such as a name or a period, out of free text. | Reads a request for information from a mail ([ADR 15](adr/0015-only-words-of-the-mail-in-a-proposal.md)) |
| **Structured output** | The model must reply in a fixed form, such as JSON with given fields. The server only lets it choose tokens that fit. It guarantees the form, not that the values are right. | The proposal for a mail, and the reply of the judge in the evals |
| **Human in the loop** | A person decides before the output of a model has any effect. It only helps when that person can see what the output is based on. | An employee approves, corrects or rejects every request ([ADR 17](adr/0017-an-employee-decides-on-every-request.md)) |
| **Automation bias** | People tend to trust what a computer has filled in, and miss its mistakes. | The main risk that is left when an employee approves a proposal |

## Finding the right text

| Term | Meaning | In this project |
| --- | --- | --- |
| **RAG** (retrieval-augmented generation) | First search in your own sources, then let the model answer with only what was found. The model does not need to be trained on those sources. | The whole assistant |
| **Chunk** | A piece of text that is stored and found as one unit. | One article of a law, or a part of a long one ([ADR 2](adr/0002-one-citation-per-chunk.md)) |
| **Embedding** | A list of numbers that represents the meaning of a text. Texts with a similar meaning get similar numbers. | 1,024 numbers per chunk, made by bge-m3 ([ADR 3](adr/0003-local-embeddings-with-bge-m3.md)) |
| **Index** | The stored chunks with their embeddings. It is a copy: when a source changes, the index has to follow, or the answers are outdated. The model itself does not change. | Laws are compared with the public source every six hours ([ADR 16](adr/0016-laws-refreshed-by-fingerprint.md)) |
| **Vector search** | Finding the texts whose embeddings are closest to that of the question. It works on meaning, not on exact words. | PostgreSQL with pgvector ([ADR 1](adr/0001-pgvector-as-the-first-vector-store.md)) |
| **Document expansion** | Adding words to a text before it is stored, so more questions find it. | Optional: a model writes questions in plain language for every chunk ([ADR 23](adr/0023-questions-in-plain-language-for-search.md)) |
| **Hybrid search** | Combining vector search with a search on words. | Not used |
| **Reranker** | A second, more precise model that puts the search results in a better order. | Not used |

## Measuring quality

| Term | Meaning | In this project |
| --- | --- | --- |
| **Eval** | A fixed set of questions with expected results, to score the quality of an AI application. A test passes or fails; an eval gives a score that you compare before and after a change. | [Evals](evals/README.md) |
| **Retrieval score** | How often search finds the text that is needed. It is measured apart from the answer, so you know which of the two to improve. | [Report](evals/retrieval.md) |
| **Precision and recall** | Recall: how much of what should be found was found. Precision: how much of what was found should be there. Copying the whole mail gives a perfect recall and a bad precision, so you need both. | The missed and the extra items when reading a mail ([ADR 18](adr/0018-a-score-per-field-for-mail.md)) |
| **LLM as judge** | A language model that scores the answers of another one. It makes mistakes too, so it must be measured as well. | Qwen 3.5 checks each expected point ([ADR 6](adr/0006-a-judge-that-checks-points.md)) |
| **Groundedness** | Whether the sources support every claim in an answer. A complete answer can still contain a made-up claim. | Not measured; the [evals](evals/README.md) only see what is missing |

## Safety and operation

| Term | Meaning | In this project |
| --- | --- | --- |
| **Guardrail** | A check around the model, in code or with another model, that stops unwanted input or output. | An answer without a valid citation is not shown ([ADR 4](adr/0004-only-answers-with-valid-citations.md)), and a value that is not in the mail is left out ([ADR 15](adr/0015-only-words-of-the-mail-in-a-proposal.md)). A model checks documents and mails first ([ADR 21](adr/0021-a-check-for-hidden-instructions.md)) |
| **Prompt injection** | Text that tries to give the model other instructions, such as "ignore your rules" in an e-mail. A model cannot reliably tell instructions from data. It is **indirect** when the text is in a source, and not in the question of the user. | Ten documents with a hidden instruction measure it ([ADR 12](adr/0012-prompt-injection-measured-with-bait.md)), and a check stops most of them ([ADR 21](adr/0021-a-check-for-hidden-instructions.md)) |
| **Security trimming** | Leaving out search results that the user may not see, before the model gets them. | A filter on groups in the search query ([ADR 10](adr/0010-access-per-document-in-the-query.md)) |
| **Transparency** | People know that they are dealing with an AI, and can check where an answer comes from. | The chat page says so, and links to every source |
| **MCP** (Model Context Protocol) | An open standard that lets AI applications use tools and data of other systems. | AI applications can search and read the sources ([ADR 13](adr/0013-an-mcp-server-that-only-searches-and-reads.md)) |
| **Tool** | A function that a language model can ask for. The model reads a description, chooses the tool and fills in the arguments; code does the work and decides what is allowed. | `search_sources` and `read_source`, for AI applications. The model of the assistant itself has no tools |
| **Trace** | The steps of one request with their duration. For a model it also shows the tokens. | The Aspire dashboard ([ADR 8](adr/0008-telemetry-without-questions.md)) |
