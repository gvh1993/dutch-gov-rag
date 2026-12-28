# 3. Local embeddings with bge-m3, exact search

- **Status:** Accepted
- **Date:** 2026-12-22

## Context

Search compares the meaning of a question with the meaning of each chunk, so both need an embedding from the same model. The texts are Dutch. Development should be free.

## Decision

- Use bge-m3 through Ollama. It is multilingual, has an MIT license, accepts texts far longer than our chunks (8,192 tokens), and needs no special prefix for questions or documents.
- The use cases depend on `IEmbeddingGenerator` from Microsoft.Extensions.AI, so another provider, such as Azure OpenAI, only changes the registration in `Infrastructure`.
- Search is exact: PostgreSQL compares the question with every chunk. An approximate index (HNSW) is faster for large tables but can miss results, and a few laws give only thousands of chunks.
- The API creates its table itself, in Development only. There is one table and its content can always be imported again, so a migration tool adds nothing yet. Since [ADR 14](0014-entity-framework-core-for-storage.md) there are migrations.
- Importing is only available in Development, because the API has no authentication.

## Compared with Qwen3-Embedding

Measured on 2026-12-28, outside the application, with the same texts, written questions and test questions as in [ADR 23](0023-questions-in-plain-language-for-search.md). The first two columns are search as it is by default, and the last two are with the written questions turned on. All vectors have 1,024 numbers, so the table in the database would stay the same.

| Model | Text only, first 5: evals (17) | Other questions (38) | With written questions, first 10: evals (17) | Other questions (38) |
| --- | --- | --- | --- | --- |
| **bge-m3** | 14 | 29 | **17** | 35 |
| Qwen3-Embedding 4B (Q4) | 15 | **32** | 16 | **37** |
| Qwen3-Embedding 4B (Q8) | **16** | **32** | 16 | **37** |
| Qwen3-Embedding 0.6B | 13 | 25 | 16 | 32 |

Qwen3 got an instruction before every question, as its makers advise. Without it, or with their standard instruction, the scores of the 4B model were 15, 30 to 33, 15 to 16, and 36.

We keep bge-m3:

- **Every variant of Qwen3 loses the question about when a Woo request may be refused.** With the written questions, article 5.1 is in place 10 with bge-m3, and in place 27 to 109 with Qwen3. The full vectors of 2,560 numbers bring it no closer than place 17. That is one of the most important questions about this law.
- The 4B model finds more with the text only, but the difference can be chance: of the 55 questions, the Q4 variant wins seven and loses three.
- It is a download of 2.5 GB instead of 1.2 GB, and embedding a question on a CPU takes about 0.3 s instead of 0.03 s. With the standard settings of Ollama it uses 8 to 10 GB of memory, too much next to `gemma4:31b` on a GPU of 32 GB.
- The 0.6B model is small enough for a CPU, but finds less.

The answers were not measured with Qwen3.

## Consequences

- Importing a large law takes minutes on a CPU: about 34 seconds for the 55 chunks of the Wet open overheid on 4 cores.
- The length of the vectors is part of the table. Another model means a migration and importing again.
- We chose the model on its properties. A first try with the Awb and the Wet open overheid (606 chunks) puts the right article in the first five results for most questions, but not for "Wanneer mag een Woo-verzoek geweigerd worden?": the grounds for refusal (Artikel 5.1) are not in the first 20 results. The law itself never uses the abbreviation "Woo". The [evals](../evals/README.md) should measure this, and tell whether keyword search next to vector search (hybrid search) helps. See [ADR 5](0005-evals-through-the-public-api.md) for the first results.
- The AppHost checks the model online at every start, so starting it needs an internet connection.
- Before the first deployment we need a way to create the schema and import laws outside Development.
